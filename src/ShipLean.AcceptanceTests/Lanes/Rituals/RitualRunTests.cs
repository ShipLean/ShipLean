using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Rituals;
using ShipLean.Application.Features.Rituals.Scheduling;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Rituals;

// A run from start to finish in the real app with a real database and a stand-in agent that goes the way agent-relay goes. Joel is an admin.
// Each journey makes its own ritual, and the page stays open while the agent acts: it must change without a reload.
[TestFixture]
public class RitualRunTests : SeededAcceptanceTest
{
    private const string ShipKey = "SHIP";

    private RitualStandInAgent? _agent;

    [OneTimeTearDown]
    public async Task StopAgentAsync()
    {
        if (_agent is not null)
        {
            await _agent.DisposeAsync();
        }
    }

    private async Task<RitualStandInAgent> AgentFor(Guid projectId)
    {
        _agent ??= await RitualStandInAgent.ConnectAsync(Page.Context.APIRequest, BaseUrl, Host.Services, ConnectionString);
        await _agent.ConnectProjectAsync(projectId);
        return _agent;
    }

    private async Task<Guid> RitualAsync(Guid projectId, Func<RitualSeeds, RitualSeeds>? arrange = null)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        var seeds = new RitualSeeds(projectId).WithName($"Journey ritual {Guid.NewGuid():N}");
        return await (arrange?.Invoke(seeds) ?? seeds).InsertAsync(connection);
    }

    private static Guid RunIdOf(string answer) => JsonDocument.Parse(answer).RootElement.GetProperty("runId").GetGuid();

    [Test]
    public async Task DueRitual_WhenTheSchedulerTicksTwice_ShouldStartOneRun()
    {
        var agent = await AgentFor(SeedIds.Projects.Ship);
        var due = TimeProvider.System.GetUtcNow().AddMinutes(-5);
        var ritual = await RitualAsync(SeedIds.Projects.Ship, seeds => seeds.WithCron($"{due.Minute} * * * *").WithNextDueAt(due));
        var page = new RitualDetailPage(Page, ShipKey, SeedIds.Projects.Ship, ritual);
        await page.OpenAsync();
        await Expect(page.Rows).ToHaveCountAsync(0);

        await using (var scope = Host.Services.CreateAsyncScope())
        {
            var scheduler = scope.ServiceProvider.GetRequiredService<RitualScheduler>();
            await scheduler.TickAsync(CancellationToken.None);
            await scheduler.TickAsync(CancellationToken.None);
        }

        await Expect(page.Rows).ToHaveCountAsync(1);
        await Expect(page.Rows.GetByTestId(RitualsTestIds.RunStateChip)).ToContainTextAsync("Starting");
        await agent.DeliverAsync();
        var runs = await Page.Context.APIRequest.GetAsync($"/api/projects/{SeedIds.Projects.Ship}/rituals/{ritual}/runs");
        var runId = JsonDocument.Parse(await runs.TextAsync()).RootElement.GetProperty("runs").EnumerateArray().Single().GetProperty("id").GetGuid();
        agent.CreatedFor(runId)["shipleanMode"]!.GetValue<string>().ShouldBe("ritual");
        await Expect(page.Rows).ToHaveCountAsync(1);
    }

    [Test]
    public async Task RunNow_WhenTheAgentFinishes_ShouldShowTheClosingMessage()
    {
        var agent = await AgentFor(SeedIds.Projects.Ship);
        var ritual = await RitualAsync(SeedIds.Projects.Ship);
        var page = new RitualDetailPage(Page, ShipKey, SeedIds.Projects.Ship, ritual);
        await page.OpenAsync();

        var runId = RunIdOf(await (await page.RunNowAsync()).TextAsync());

        await Expect(page.Rows).ToHaveCountAsync(1);
        await Expect(page.Panel).ToHaveAttributeAsync("data-state", "starting");
        await agent.DeliverAsync();
        await agent.ThinkAsync(runId, "Reading the lock files");
        await Expect(page.Panel).ToHaveAttributeAsync("data-state", "working");
        await agent.FinishAsync(runId, "Nothing is behind.");
        await Expect(page.Panel).ToHaveAttributeAsync("data-state", "completed");
        await Expect(page.Closing).ToContainTextAsync("Nothing is behind.");
        await Expect(page.PanelChip).ToContainTextAsync("Completed");
    }

    [Test]
    public async Task RunNow_WhenTheProjectHasNoConnection_ShouldSayWhyAndKeepTheBlockedRun()
    {
        await using (var connection = new NpgsqlConnection(ConnectionString))
        {
            await connection.OpenAsync();
            await ProjectRituals.SetEnabledAsync(connection, SeedIds.Projects.Mob);
        }
        await RitualStandInAgent.DisconnectProjectAsync(ConnectionString, SeedIds.Projects.Mob);
        var ritual = await RitualAsync(SeedIds.Projects.Mob);
        var page = new RitualDetailPage(Page, "MOB", SeedIds.Projects.Mob, ritual);
        await page.OpenAsync();

        var answer = await page.RunNowAsync();

        answer.Ok.ShouldBeFalse();
        await Expect(page.RunNowError).ToBeVisibleAsync();
        await Expect(page.RunNowError).ToContainTextAsync("connection");
        await Expect(page.Rows).ToHaveCountAsync(1);
        await Expect(page.Rows.GetByTestId(RitualsTestIds.RunStateChip)).ToContainTextAsync("Blocked");
    }

    [Test]
    public async Task WaitingRun_WhenTheAdminAnswers_ShouldGoOnToTheClosingMessage()
    {
        var agent = await AgentFor(SeedIds.Projects.Ship);
        var ritual = await RitualAsync(SeedIds.Projects.Ship);
        var page = new RitualDetailPage(Page, ShipKey, SeedIds.Projects.Ship, ritual);
        await page.OpenAsync();
        var runId = RunIdOf(await (await page.RunNowAsync()).TextAsync());
        await agent.DeliverAsync();

        await agent.AskAsync(runId, "Is 3.2 released, or should I compare the docs with 3.1?");

        await Expect(page.Panel).ToHaveAttributeAsync("data-state", "needsInput");
        await Expect(page.Question).ToContainTextAsync("Is 3.2 released");
        await page.ReplyText.FillAsync("3.2 is released. Compare the docs with it.");
        await page.SendReplyAsync();
        await Expect(page.Answered).ToBeVisibleAsync();
        await Expect(page.ReplyText).ToHaveCountAsync(0);
        await agent.DeliverAsync();
        agent.PromptsFor(runId).Single()["agentActivity"]!["content"]!["body"]!.GetValue<string>().ShouldBe("3.2 is released. Compare the docs with it.");
        await agent.FinishAsync(runId, "The docs match 3.2.");
        await Expect(page.Panel).ToHaveAttributeAsync("data-state", "completed");
        await Expect(page.Closing).ToContainTextAsync("The docs match 3.2.");
        await Expect(page.Answered).ToHaveCountAsync(0);
    }

    [Test]
    public async Task WaitingRun_WhenTheAdminStopsIt_ShouldEndOnlyWhenTheAgentSaysSo()
    {
        var agent = await AgentFor(SeedIds.Projects.Ship);
        var ritual = await RitualAsync(SeedIds.Projects.Ship);
        var page = new RitualDetailPage(Page, ShipKey, SeedIds.Projects.Ship, ritual);
        await page.OpenAsync();
        var runId = RunIdOf(await (await page.RunNowAsync()).TextAsync());
        await agent.DeliverAsync();
        await agent.AskAsync(runId, "Which branch should I use?");
        await Expect(page.Question).ToContainTextAsync("Which branch");

        await page.ConfirmStopAsync();

        await Expect(page.Stopping).ToBeVisibleAsync();
        await Expect(page.Panel).ToHaveAttributeAsync("data-state", "needsInput");
        await agent.DeliverAsync();
        agent.PromptsFor(runId).Single()["agentActivity"]!["signal"]!.GetValue<string>().ShouldBe("stop");
        await agent.FinishAsync(runId, "Stopped as asked.");
        await Expect(page.Panel).ToHaveAttributeAsync("data-state", "canceled");
        await Expect(page.Stopping).ToHaveCountAsync(0);
    }

    [Test]
    public async Task MenuMark_WhenAnAdminOpensTheFailedRun_ShouldGoAway()
    {
        var agent = await AgentFor(SeedIds.Projects.Ship);
        var ritual = await RitualAsync(SeedIds.Projects.Ship);
        var started = await Page.Context.APIRequest.PostAsync(
            $"/api/projects/{SeedIds.Projects.Ship}/rituals/{ritual}/run-now",
            new APIRequestContextOptions { Headers = new Dictionary<string, string> { ["X-ShipLean-Client"] = "ritual-run-journey" } });
        started.Ok.ShouldBeTrue(await started.TextAsync());
        var runId = RunIdOf(await started.TextAsync());
        await agent.DeliverAsync();
        var page = new RitualDetailPage(Page, ShipKey, SeedIds.Projects.Ship, ritual);
        await Page.GotoAsync($"/p/{ShipKey}/rituals");
        await Expect(Page.GetByTestId(RitualsTestIds.List)).ToBeVisibleAsync();
        await Expect(page.MenuMark).ToHaveCountAsync(0);

        await agent.FailAsync(runId, "The checkout failed.");

        await Expect(page.MenuMark).ToHaveTextAsync("1");
        await page.OpenAsync();
        await Expect(page.MenuMark).ToHaveTextAsync("1");
        await page.OpenRunAndMarkSeenAsync(page.Rows);
        await Expect(page.Panel).ToHaveAttributeAsync("data-state", "failed");
        await Expect(page.MenuMark).ToHaveCountAsync(0);
    }
}
