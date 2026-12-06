using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using ShipLean.Application.Features.TaskChanges.Queue;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.TaskChanges;
using ShipLean.Contracts.TaskChanges.Dtos;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.TaskChanges;
using ShipLean.TestSupport.Usage;
using static ShipLean.TestSupport.TaskChanges.FakeCodeHost;

namespace ShipLean.WebApi.Tests.TaskChanges.Queue;

// SHIP-2460: commits sent while the code host is rate limiting are queued, not refused, and CommitQueueWorker puts them on the
// item later. Each test gets its own CodeHostPause, so one test's rate limit never pauses the next.
[TestFixture]
public class CommitQueueTests : ApiFixture
{
    private const string Storefront = "https://github.com/acme/storefront";

    private readonly FakeCodeHost _host = new();
    private CodeHostPause _pause = new();
    private FakeTimeProvider _clock = null!;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.AddFakeCodeHost(_host);
        services.AddTransient(_ => _pause);
    };

    [SetUp]
    public void Arrange()
    {
        _host.Outage = null;
        _pause = new CodeHostPause();
        // Ahead of the host's clock by more than the default pause, so a commit queued during the test is already due.
        _clock = new FakeTimeProvider(TimeProvider.System.GetUtcNow() + CodeHostPause.DefaultWait + TimeSpan.FromMinutes(1));
    }

    [Test]
    public async Task AddCommits_WhenHostRateLimits_ShouldQueueInsteadOfFailing()
    {
        var item = await NewItemAsync();
        _host.Outage = 429;

        var outcome = await AddAsync(item, Shas.First, Shas.Second);

        outcome.Added.ShouldBeEmpty();
        outcome.Queued.Select(q => q.Sha).ShouldBe([Shas.First, Shas.Second]);
        (await CommitCountAsync(item)).ShouldBe(0);
        (await WaitingAsync(item)).ShouldBe([Shas.First, Shas.Second]);
        (await SectionAsync(item)).QueuedCommits.ShouldBe(2);
    }

    [Test]
    public async Task AddCommits_WhenHostIsPaused_ShouldQueueWithoutAskingIt()
    {
        var item = await NewItemAsync();
        _pause.Pause("github.com", TimeSpan.FromMinutes(10), TimeProvider.System.GetUtcNow());
        var reads = _host.CommitReads;

        var outcome = await AddAsync(item, Shas.First);

        outcome.Queued.ShouldHaveSingleItem();
        _host.CommitReads.ShouldBe(reads);
    }

    [Test]
    public async Task AddCommits_WhenRateLimitedCommitIsAlreadyOnTheItem_ShouldSkipNotQueue()
    {
        var item = await NewItemAsync();
        await AddAsync(item, Shas.First);
        _host.Outage = 429;

        var outcome = await AddAsync(item, Shas.First[..7], Shas.Second);

        outcome.Skipped.Select(s => s.Sha).ShouldBe([Shas.First]);
        outcome.Queued.Select(q => q.Sha).ShouldBe([Shas.Second]);
    }

    [Test]
    public async Task AddCommits_WhenMigrationIsRateLimited_ShouldStillRefuse()
    {
        var item = await NewItemAsync();
        _host.Outage = 429;

        var refused = async () => await AddAsync(item, CommitSource.Migration, Shas.First);

        (await refused.ShouldThrowAsync<ApiException>()).Code.ShouldBe(ApiErrorCodes.RateLimited);
        (await WaitingAsync(item)).ShouldBeEmpty();
    }

    [Test]
    public async Task RunDue_WhenHostAnswersAgain_ShouldAddQueuedCommitsAndWriteOneRevision()
    {
        var item = await NewItemAsync();
        _host.Outage = 429;
        await AddAsync(item, Shas.First, Shas.Second);
        _host.Outage = null;
        Host.ActAs(null);

        var tried = await Worker().RunDueAsync(CancellationToken.None);

        tried.ShouldBeGreaterThanOrEqualTo(2);
        var listed = await ListAsync(item);
        listed.Select(c => c.Sha).ShouldBe([Shas.First, Shas.Second]);
        listed.ShouldAllBe(c => c.AddedVia == CommitSource.AddCommits);
        (await WaitingAsync(item)).ShouldBeEmpty();
        (await ResultsAsync(item)).ShouldBe(["added", "added"]);
        (await RevisionsAsync(item)).Count(r => r.Contains("Commits +2", StringComparison.Ordinal)).ShouldBe(1);
        var usage = (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();
        usage.Events.ShouldContain(e => e.Name == UsageEventNames.TaskCommitsQueued && e.ProjectId == SeedIds.Projects.Ship);
        usage.Events.Count(e => e.Name == UsageEventNames.TaskCommitsQueueResolved && e.ProjectId == SeedIds.Projects.Ship).ShouldBeGreaterThanOrEqualTo(2);
    }

    [Test]
    public async Task RunDue_WhenStillRateLimited_ShouldWaitWithoutUsingATry()
    {
        var item = await NewItemAsync();
        _host.Outage = 429;
        await AddAsync(item, Shas.First);

        await Worker().RunDueAsync(CancellationToken.None);

        (await WaitingAsync(item)).ShouldBe([Shas.First]);
        await using var connection = await OpenDatabaseAsync();
        var row = await connection.QuerySingleAsync<(int Attempts, DateTime Next)>(
            "SELECT attempts, next_attempt_at FROM work_item_commit_queue WHERE work_item_id = @item", new { item });
        row.Attempts.ShouldBe(0);
        new DateTimeOffset(DateTime.SpecifyKind(row.Next, DateTimeKind.Utc)).ShouldBeGreaterThanOrEqualTo(_clock.GetUtcNow() + CodeHostPause.DefaultWait - TimeSpan.FromSeconds(1));
    }

    [Test]
    public async Task RunDue_WhenQueuedCommitIsMissing_ShouldGiveUpWithACommentOnTheItem()
    {
        var item = await NewItemAsync();
        _host.Outage = 429;
        await AddAsync(item, Shas.Missing);
        _host.Outage = null;
        Host.ActAs(null);

        await Worker().RunDueAsync(CancellationToken.None);

        (await WaitingAsync(item)).ShouldBeEmpty();
        (await ResultsAsync(item)).ShouldBe(["missing"]);
        await using var connection = await OpenDatabaseAsync();
        var comment = await connection.QuerySingleAsync<(string Body, string AgentName)>(
            "SELECT body, agent_name AS AgentName FROM comment WHERE work_item_id = @item AND archived_at IS NULL", new { item });
        comment.Body.ShouldContain($"could not add commit {Shas.Missing}");
        comment.AgentName.ShouldBe(CommitQueueWorker.AgentName);
    }

    [Test]
    public async Task RunDue_WhenRepositoryStaysUnreadable_ShouldRetryThenGiveUp()
    {
        var item = await NewItemAsync();
        _host.Outage = 429;
        await AddAsync(item, Shas.First);
        _host.Outage = 0;
        var worker = Worker();

        for (var attempt = 1; attempt <= CommitQueueWorker.MaxAttempts; attempt++)
        {
            await worker.RunDueAsync(CancellationToken.None);
            _clock.Advance(TimeSpan.FromHours(2));
        }

        (await ResultsAsync(item)).ShouldBe(["unreadable"]);
        (await CommitCountAsync(item)).ShouldBe(0);
    }

    private CommitQueueWorker Worker()
        => new(Host.Services.GetRequiredService<CommitQueueRows>(), _pause, Host.Services.GetRequiredService<IServiceScopeFactory>(), Host.Services.GetRequiredService<IUsageEvents>(), _clock, NullLogger<CommitQueueWorker>.Instance);

    private Task<AddCommitsOutcome> AddAsync(Guid item, params string[] shas) => AddAsync(item, CommitSource.AddCommits, shas);

    private async Task<AddCommitsOutcome> AddAsync(Guid item, CommitSource via, params string[] shas)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ITaskCommits>().AddAsync(item, [.. shas.Select(s => new CommitRef(Storefront, s))], via);
    }

    private async Task<IReadOnlyList<TaskCommit>> ListAsync(Guid item)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ITaskCommits>().ListAsync(item);
    }

    private async Task<IReadOnlyList<string>> WaitingAsync(Guid item)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return [.. (await scope.ServiceProvider.GetRequiredService<ITaskCommits>().ListQueuedAsync(item)).Select(q => q.Sha)];
    }

    private async Task<TaskCommitsSectionDto> SectionAsync(Guid item)
    {
        using var response = await Api.GetAsync($"api/work-items/{item}/commits");
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return JsonSerializer.Deserialize<TaskCommitsSectionDto>(await response.Content.ReadAsStringAsync(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }

    private async Task<Guid> NewItemAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        return await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("task").InsertAsync(connection);
    }

    private async Task<int> CommitCountAsync(Guid item)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.ExecuteScalarAsync<int>("SELECT count(*)::int FROM work_item_commit WHERE work_item_id = @item AND archived_at IS NULL", new { item });
    }

    private async Task<List<string>> ResultsAsync(Guid item)
    {
        await using var connection = await OpenDatabaseAsync();
        return [.. await connection.QueryAsync<string>("SELECT result FROM work_item_commit_queue WHERE work_item_id = @item ORDER BY queued_at, sha", new { item })];
    }

    private async Task<List<string>> RevisionsAsync(Guid item)
    {
        await using var connection = await OpenDatabaseAsync();
        return [.. await connection.QueryAsync<string>("SELECT changes::text FROM revision WHERE work_item_id = @item ORDER BY rev", new { item })];
    }
}
