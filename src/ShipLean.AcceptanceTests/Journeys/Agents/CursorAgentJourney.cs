using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.AgentPanel;
using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.Application.Features.AgentDispatch.Cursor;
using ShipLean.TestSupport.Cursor;

namespace ShipLean.AcceptanceTests.Journeys.Agents;

// Start agent on a project whose connection is a Cursor connection at a FakeCursorServer: the agent is created on the fake and the panel shows it
// working; the run watcher reads the run to its FINISHED status and the panel shows it done; the session end archives the agent on the fake.
// The acceptance host has no delivery loop, so the test runs the due delivery itself and hands the session to the app's own run watcher.
// The watcher's own 30 s loop IS live in the acceptance host, so the fake's stream and run answers are scripted before Start agent: whichever pass reads the run first sees the same script.
[TestFixture]
public class CursorAgentJourney : CursorJourneyTest
{
    [Test]
    public async Task Start_WhenCursorRunsTheAgentToTheEnd_ShouldShowWorkingThenDoneAndArchiveTheAgent()
    {
        // Arrange: a Cursor connection at the fake (its stream ends FINISHED) and a story on a project that uses it.
        await using var cursor = await FakeCursorServer.StartAsync();
        await ConnectProjectAsync(cursor, 5);
        var (itemId, key) = await CreateStoryAsync("Cursor run");
        await new WorkItemScreen(Page).OpenAsync("SHIP", key);
        var panel = new AgentPanelScreen(Page);

        // The run is scripted first: Cursor streams a first thought and closes, and says RUNNING when the run is read after it.
        cursor.Answer(CursorWire.StreamRun, 200, "event: thought\ndata: {\"text\":\"Reading the item\"}\n\n", CursorWire.SseType);
        cursor.Answer(CursorWire.GetRun, 200, """{"status":"RUNNING"}""");

        // Act 1: Start agent, then the delivery creates the agent on Cursor.
        var started = await Page.RunAndWaitForApiAsync($"/api/work-items/{itemId}/agent-session", "POST", () => panel.Start.ClickAsync());
        var sessionId = JsonDocument.Parse(await started.TextAsync()).RootElement.GetProperty("sessionId").GetGuid();
        await DeliverDueAsync();
        cursor.Received.Count(r => r.Route == CursorWire.CreateAgent).ShouldBe(1);

        // Act 2: the watcher reads the run; it reconnects while the run is not terminal.
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var watcher = Host.Services.GetRequiredService<CursorRunWatcher>();
        var reading = watcher.ReadAsync(sessionId, limit.Token);

        // Assert 1: the panel shows the agent working.
        await Expect(panel.State).ToHaveAttributeAsync("data-state", "working");

        // Act 3: Cursor ends the run FINISHED on the next read.
        cursor.Answer(CursorWire.StreamRun, 200, CursorWire.StreamBody, CursorWire.SseType);
        cursor.Answer(CursorWire.GetRun, 200, CursorWire.RunBody);
        await reading;

        // Assert 2: the panel shows it done and Cursor was told to archive the agent.
        await Expect(panel.State).ToHaveAttributeAsync("data-state", "completed");
        cursor.Received.ShouldContain(r => r.Route == CursorWire.Archive);
    }
}
