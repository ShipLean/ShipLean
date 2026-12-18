using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ShipLean.Application.Features.Design;
using ShipLean.Contracts;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.TaskChanges;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.TaskChanges;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Design.Reading;

// DesignReader and DesignReadWorker over a project of the test's own, the fake code host (acme/aurora) and a stub engine. The clock
// is the test's, and the hosted loop never starts.
[TestFixture]
public class DesignReaderTests : ApiFixture
{
    private const string Aurora = "https://github.com/acme/aurora";
    private const string Secret = "https://github.com/acme/secret";
    private const string HeadSha = "a0b1c2d3e4f5061728394a5b6c7d8e9f01234567";
    private const string NewHead = "b0b1c2d3e4f5061728394a5b6c7d8e9f01234567";

    private static readonly DateTimeOffset Start = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeCodeHost _fake = new();
    private readonly StubDesignEngine _engine = new();
    private ScriptedCodeHost _host = null!;
    private FakeTimeProvider _clock = null!;
    private DesignHostPause _pause = null!;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        _host = new ScriptedCodeHost(_fake);
        services.RemoveAll<ICodeHost>();
        services.AddSingleton<ICodeHost>(_host);
    };

    [SetUp]
    public void Arrange()
    {
        _fake.ResetCounts();
        _fake.Outage = null;
        _fake.RetryIn = null;
        _fake.FileOutage = null;
        _fake.FileOutagePath = null;
        _host.OnHeadRead = null;
        _host.Head = null;
        _host.ShowAll();
        _engine.Problem = null;
        _engine.Rated = 0;
        _engine.Tokens = "design/tokens.css";
        _clock = new FakeTimeProvider(Start);
        _pause = new DesignHostPause();
    }

    private DesignSystemRows Rows => Host.Services.GetRequiredService<DesignSystemRows>();

    private DesignReader NewReader()
        => new(
            Host.Services.GetRequiredService<NpgsqlDataSource>(), Rows, Host.Services.GetRequiredService<IServiceScopeFactory>(), _engine, _pause, _clock,
            NullLogger<DesignReader>.Instance);

    private async Task<Guid> ProjectAsync(bool designOn = true, string? repoUrl = Aurora, string? branch = null)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        await ProjectDesign.SetEnabledAsync(connection, project.Id, designOn);
        await connection.ExecuteAsync("UPDATE project SET repo_url = @repoUrl, repo_base_branch = @branch WHERE id = @id", new { id = project.Id, repoUrl, branch });
        return project.Id;
    }

    // Only this test's projects are due for a worker pass.
    private async Task OnlyAsync(params Guid[] projects)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET design_enabled = false WHERE NOT (id = ANY(@projects))", new { projects });
    }

    private async Task SetRepoAsync(Guid project, string repoUrl)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET repo_url = @repoUrl WHERE id = @project", new { project, repoUrl });
    }

    private async Task<DesignSystemRow> RowAsync(Guid project) => (await Rows.GetAsync(project))!;

    private async Task<DesignSystemRow> ReadGoodAsync(Guid project)
    {
        await NewReader().ReadAsync(project);
        return await RowAsync(project);
    }

    [Test]
    public async Task Read_WhenFirstRead_ShouldSaveAnOkReading()
    {
        var project = await ProjectAsync();

        await NewReader().ReadAsync(project);

        var row = await RowAsync(project);
        (row.Status, row.HeadSha, row.Sha, row.ReadAt, row.NextReadAt, row.LeaseUntil, row.RulesVersion, row.Reading!.Name)
            .ShouldBe((DesignSystemStatus.Ok, HeadSha, HeadSha, Start, Start + DesignRules.ReadEvery, null, DesignRules.Version, "Aurora"));
        row.CommittedAt.ShouldBe(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
    }

    [Test]
    public async Task Read_WhenFirstRead_ShouldGiveTheEngineTokensReadmeAgentFilesAndSixLogos()
    {
        var project = await ProjectAsync();

        await NewReader().ReadAsync(project);

        _engine.LastFiles!.Texts.Keys.Order(StringComparer.Ordinal).ShouldBe([
            "AGENTS.md", "design/README.md", "design/logo/favicon.svg", "design/logo/lockup-dark.svg", "design/logo/lockup-light.svg",
            "design/logo/mark-dark.svg", "design/logo/mark.svg", "design/logo/mono.svg", "design/tokens.css"]);
        _engine.LastFiles.Paths.ShouldContain(DesignRules.ManifestPath);
    }

    [Test]
    public async Task Read_WhenHeadIsTheSame_ShouldReadNothingMoreThanTheHead()
    {
        var project = await ProjectAsync();
        await NewReader().ReadAsync(project);
        var trees = _fake.TreeReads;
        _clock.Advance(DesignRules.ReadEvery);

        await NewReader().ReadAsync(project);

        var row = await RowAsync(project);
        (_fake.TreeReads, _engine.Rated, _fake.HeadReads, row.ReadAt, row.NextReadAt).ShouldBe((trees, 1, 2, _clock.GetUtcNow(), _clock.GetUtcNow() + DesignRules.ReadEvery));
    }

    [Test]
    public async Task Read_WhenHeadIsNew_ShouldReadAgain()
    {
        var project = await ProjectAsync();
        await NewReader().ReadAsync(project);
        _host.Head = NewHead;

        await NewReader().ReadAsync(project);

        var row = await RowAsync(project);
        (_engine.Rated, row.HeadSha, row.Sha).ShouldBe((2, NewHead, NewHead));
    }

    [Test]
    public async Task Read_WhenRulesVersionChanged_ShouldReadAgain()
    {
        var project = await ProjectAsync();
        var first = await ReadGoodAsync(project);
        await Rows.SaveAsync(first with { RulesVersion = DesignRules.Version - 1 });

        await NewReader().ReadAsync(project);

        (_engine.Rated, (await RowAsync(project)).RulesVersion).ShouldBe((2, DesignRules.Version));
    }

    [Test]
    public async Task Read_WhenManifestIsBrokenAfterAGoodOne_ShouldBeStaleAndKeepTheReading()
    {
        var project = await ProjectAsync();
        await NewReader().ReadAsync(project);
        _host.Head = NewHead;
        _engine.Problem = "has a JSON error on line 18";

        await NewReader().ReadAsync(project);

        var row = await RowAsync(project);
        (row.Status, row.Problem, row.ProblemSha, row.HeadSha, row.Sha, row.Reading?.Name)
            .ShouldBe((DesignSystemStatus.Stale, "has a JSON error on line 18", NewHead, NewHead, HeadSha, "Aurora"));
    }

    [Test]
    public async Task Read_WhenManifestIsBrokenAndThereWasNothingBefore_ShouldBeBroken()
    {
        var project = await ProjectAsync();
        _engine.Problem = "names no tokens file";

        await NewReader().ReadAsync(project);

        var row = await RowAsync(project);
        (row.Status, row.Problem, row.Reading, row.Sha).ShouldBe((DesignSystemStatus.Broken, "names no tokens file", null, null));
    }

    [Test]
    public async Task Read_WhenTokensFileIsNotThere_ShouldBeBrokenWithThePath()
    {
        var project = await ProjectAsync();
        _host.Hide("design/tokens.css");

        await NewReader().ReadAsync(project);

        var row = await RowAsync(project);
        (row.Status, row.Problem).ShouldBe((DesignSystemStatus.Broken, "names a tokens file that isn’t there: design/tokens.css"));
    }

    [Test]
    public async Task Read_WhenManifestWasDeleted_ShouldBeNoManifestAndClearTheReading()
    {
        var project = await ProjectAsync();
        await NewReader().ReadAsync(project);
        _host.Head = NewHead;
        _host.Hide(DesignRules.ManifestPath);

        await NewReader().ReadAsync(project);

        var row = await RowAsync(project);
        (row.Status, row.Reading, row.Sha, row.HeadSha).ShouldBe((DesignSystemStatus.NoManifest, null, null, NewHead));
    }

    [Test]
    public async Task Read_WhenHostIsUnreadable_ShouldKeepTheReadingAndWaitAnHour()
    {
        var project = await ProjectAsync();
        await NewReader().ReadAsync(project);
        _clock.Advance(DesignRules.ReadEvery);
        _fake.Outage = 403;

        await NewReader().ReadAsync(project);

        var row = await RowAsync(project);
        (row.Status, row.Reading?.Name, row.Sha, row.ReadAt, row.NextReadAt).ShouldBe((DesignSystemStatus.Unreadable, "Aurora", HeadSha, _clock.GetUtcNow(), _clock.GetUtcNow().AddHours(1)));
    }

    [Test]
    public async Task Read_WhenAddressIsRefused_ShouldSaveUnreadableWithoutAskingTheHost()
    {
        var project = await ProjectAsync(repoUrl: "https://example.org/acme/aurora");

        await NewReader().ReadAsync(project);

        var row = await RowAsync(project);
        (row.Status, row.Reading, _fake.HeadReads, row.LeaseUntil).ShouldBe((DesignSystemStatus.Unreadable, null, 0, null));
    }

    [Test]
    public async Task Read_WhenRateLimited_ShouldChangeNothingButNextReadAt()
    {
        var project = await ProjectAsync();
        var good = await ReadGoodAsync(project);
        _clock.Advance(DesignRules.ReadEvery);
        _fake.Outage = 429;
        _fake.RetryIn = TimeSpan.FromMinutes(5);

        await NewReader().ReadAsync(project);

        var row = await RowAsync(project);
        (row.Status, row.ReadAt, row.Sha, row.HeadSha, row.Reading!.TokensCss, row.RulesVersion, row.NextReadAt)
            .ShouldBe((good.Status, good.ReadAt, good.Sha, good.HeadSha, good.Reading!.TokensCss, good.RulesVersion, _clock.GetUtcNow().AddMinutes(5)));
    }

    [TestCase("design/design-system.json")]
    [TestCase("design/tokens.css")]
    [TestCase("design/README.md")]
    public async Task Read_WhenAFileIsRateLimitedAfterAReading_ShouldChangeNothingButNextReadAt(string path)
    {
        var project = await ProjectAsync();
        var good = await ReadGoodAsync(project);
        _clock.Advance(DesignRules.ReadEvery);
        _host.Head = NewHead;
        _fake.FileOutage = 429;
        _fake.FileOutagePath = path;
        _fake.RetryIn = TimeSpan.FromMinutes(5);

        await NewReader().ReadAsync(project);

        var row = await RowAsync(project);
        (row.Status, row.Problem, row.ReadAt, row.Sha, row.HeadSha, row.Reading!.TokensCss, row.NextReadAt, row.LeaseUntil)
            .ShouldBe((good.Status, good.Problem, good.ReadAt, good.Sha, good.HeadSha, good.Reading!.TokensCss, _clock.GetUtcNow().AddMinutes(5), null));
        _pause.Until("github.com", _clock.GetUtcNow()).ShouldBe(_clock.GetUtcNow().AddMinutes(5));
    }

    [TestCase("design/design-system.json")]
    [TestCase("design/tokens.css")]
    [TestCase("design/README.md")]
    public async Task Read_WhenAFileIsRateLimitedWithNoReadingBefore_ShouldStayNotReadAndWaitFifteenMinutes(string path)
    {
        var project = await ProjectAsync();
        _fake.FileOutage = 429;
        _fake.FileOutagePath = path;

        await NewReader().ReadAsync(project);

        var row = await RowAsync(project);
        (row.ReadAt, row.Reading, row.HeadSha, row.NextReadAt, row.LeaseUntil).ShouldBe((null, null, null, Start.AddMinutes(15), null));
    }

    [Test]
    public async Task RunDue_WhenAHostRateLimitsWithoutAWait_ShouldGiveEveryProjectOnItTheSameTime()
    {
        var first = await ProjectAsync();
        var second = await ProjectAsync();
        await OnlyAsync(first, second);
        _fake.Outage = 429;
        var worker = new DesignReadWorker(Rows, NewReader(), _clock, NullLogger<DesignReadWorker>.Instance);

        await worker.RunDueAsync(CancellationToken.None);

        var rows = new[] { await RowAsync(first), await RowAsync(second) };
        rows.Select(r => r.NextReadAt).ShouldBe([Start.AddMinutes(15), Start.AddMinutes(15)]);
    }

    [Test]
    public async Task RunDue_WhenSeveralAreDue_ShouldLeaseOnlyTheOneBeingRead()
    {
        var projects = new[] { await ProjectAsync(), await ProjectAsync(), await ProjectAsync() };
        await OnlyAsync(projects);
        var leased = new List<int>();
        _host.OnHeadRead = async () => leased.Add((await Task.WhenAll(projects.Select(id => Rows.GetAsync(id)))).Count(r => r?.LeaseUntil is not null));
        var worker = new DesignReadWorker(Rows, NewReader(), _clock, NullLogger<DesignReadWorker>.Instance);

        var worked = await worker.RunDueAsync(CancellationToken.None);

        worked.ShouldBe(3);
        string.Join(",", leased).ShouldBe("1,1,1");
    }

    [Test]
    public async Task Read_WhenTheBranchHasSpacesAround_ShouldReadAndSaveTheTrimmedBranch()
    {
        var project = await ProjectAsync(branch: " main ");
        await OnlyAsync(project);

        await NewReader().ReadAsync(project);
        var worked = await new DesignReadWorker(Rows, NewReader(), _clock, NullLogger<DesignReadWorker>.Instance).RunDueAsync(CancellationToken.None);

        var row = await RowAsync(project);
        (row.Status, row.Branch, worked).ShouldBe((DesignSystemStatus.Ok, "main", 0));
    }

    [Test]
    public async Task Read_WhenRateLimitedWithoutAnAnswerOnTheWait_ShouldWaitFifteenMinutes()
    {
        var project = await ProjectAsync();
        _fake.Outage = 429;

        await NewReader().ReadAsync(project);

        var row = await RowAsync(project);
        (row.Status, row.ReadAt, row.Reading, row.NextReadAt, row.LeaseUntil).ShouldBe((DesignSystemStatus.Unreadable, null, null, Start.AddMinutes(15), null));
    }

    [Test]
    public async Task Read_WhenRateLimitedAfterTheRepositoryChanged_ShouldSaveAFreshRowForTheNewOne()
    {
        var project = await ProjectAsync();
        await NewReader().ReadAsync(project);
        await SetRepoAsync(project, Secret);
        _fake.Outage = 429;
        _fake.RetryIn = TimeSpan.FromMinutes(5);

        await NewReader().ReadAsync(project);

        var row = await RowAsync(project);
        (row.RepoUrl, row.Reading, row.ReadAt, row.NextReadAt).ShouldBe((Secret, null, null, Start.AddMinutes(5)));
    }

    [Test]
    public async Task Read_WhenRepoUrlChanged_ShouldDropTheOldReading()
    {
        var project = await ProjectAsync();
        await NewReader().ReadAsync(project);
        await SetRepoAsync(project, Secret);

        await NewReader().ReadAsync(project);

        var row = await RowAsync(project);
        (row.RepoUrl, row.Status, row.Reading, row.Sha).ShouldBe((Secret, DesignSystemStatus.Unreadable, null, null));
    }

    [Test]
    public async Task Read_WhenTwoReadersRace_ShouldReadOnce()
    {
        var project = await ProjectAsync();

        await Task.WhenAll(NewReader().ReadAsync(project), NewReader().ReadAsync(project));

        (_fake.TreeReads, _engine.Rated).ShouldBe((1, 1));
    }

    [Test]
    public async Task RunDue_WhenAHostRateLimits_ShouldStopTheRestOfThePassForThatHost()
    {
        var first = await ProjectAsync();
        var second = await ProjectAsync();
        await OnlyAsync(first, second);
        _fake.Outage = 429;
        _fake.RetryIn = TimeSpan.FromMinutes(5);
        var worker = new DesignReadWorker(Rows, NewReader(), _clock, NullLogger<DesignReadWorker>.Instance);

        var worked = await worker.RunDueAsync(CancellationToken.None);

        var rows = new[] { await RowAsync(first), await RowAsync(second) };
        (worked, _fake.HeadReads, rows.Count(r => r.ReadAt is null && r.LeaseUntil is null)).ShouldBe((2, 1, 2));
    }

    [Test]
    public async Task RunDue_WhenDesignIsOff_ShouldSkipTheProject()
    {
        var off = await ProjectAsync(designOn: false);
        var on = await ProjectAsync();
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync("UPDATE project SET design_enabled = false WHERE id <> @on AND id <> @off", new { on, off });
        }

        var worker = new DesignReadWorker(Rows, NewReader(), _clock, NullLogger<DesignReadWorker>.Instance);

        var worked = await worker.RunDueAsync(CancellationToken.None);

        (worked, await Rows.GetAsync(off), (await RowAsync(on)).Status).ShouldBe((1, null, DesignSystemStatus.Ok));
    }

    [Test]
    public async Task RunDue_WhenProjectIsRead_ShouldNotWorkItAgainUntilItIsDue()
    {
        var project = await ProjectAsync();
        await OnlyAsync(project);
        var worker = new DesignReadWorker(Rows, NewReader(), _clock, NullLogger<DesignReadWorker>.Instance);
        await worker.RunDueAsync(CancellationToken.None);

        var again = await worker.RunDueAsync(CancellationToken.None);
        _clock.Advance(DesignRules.ReadEvery);
        var due = await worker.RunDueAsync(CancellationToken.None);

        (again, due, _fake.HeadReads).ShouldBe((0, 1, 2));
    }
}
