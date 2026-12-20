using ShipLean.Application.Features.AgentDispatch.Cursor;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Watch;

[TestFixture]
internal class CursorRunMapTests : CursorWatchFixture
{
    private static readonly Guid Session = Guid.Parse("00000000-0000-4000-8000-000000000001");

    [Test]
    public void Progress_WhenThought_ShouldBeAnEphemeralThoughtWithTheText()
    {
        var activity = CursorRunMap.Progress(Session, "run-1", new CursorRunEvent("thought", "Reading the schema.", null));

        activity.ShouldNotBeNull();
        (activity.Type, activity.Body, activity.Ephemeral).ShouldBe(("thought", "Reading the schema.", true));
    }

    [Test]
    public void Progress_WhenAction_ShouldBeAnActionWithTheTextAsItsAction()
    {
        var activity = CursorRunMap.Progress(Session, "run-1", new CursorRunEvent("action", "Edit src/App.cs", null));

        activity.ShouldNotBeNull();
        (activity.Type, activity.Action, activity.Body, activity.Ephemeral).ShouldBe(("action", "Edit src/App.cs", null, false));
    }

    [TestCase("response")]
    [TestCase("error")]
    [TestCase("status")]
    [TestCase("something-new")]
    public void Progress_WhenAnotherKind_ShouldBeNothing(string kind)
    {
        CursorRunMap.Progress(Session, "run-1", new CursorRunEvent(kind, "text", "RUNNING")).ShouldBeNull();
    }

    [Test]
    public void Progress_WhenTheSameEventIsReadTwice_ShouldGetTheSameId()
    {
        var first = CursorRunMap.Progress(Session, "run-1", new CursorRunEvent("thought", "Same", null));
        var again = CursorRunMap.Progress(Session, "run-1", new CursorRunEvent("thought", "Same", null));
        var other = CursorRunMap.Progress(Session, "run-2", new CursorRunEvent("thought", "Same", null));

        again?.Id.ShouldBe(first?.Id);
        other?.Id.ShouldNotBe(first?.Id);
        first.ShouldNotBeNull();
    }

    [Test]
    public void Progress_WhenTheSameTextHasDifferentEventIds_ShouldGetDifferentIdsAndTheSameEventIdTheSameId()
    {
        var first = CursorRunMap.Progress(Session, "run-1", new CursorRunEvent("action", "Run tests", null, "1"));
        var second = CursorRunMap.Progress(Session, "run-1", new CursorRunEvent("action", "Run tests", null, "2"));
        var replay = CursorRunMap.Progress(Session, "run-1", new CursorRunEvent("action", "Run tests", null, "2"));

        second?.Id.ShouldNotBe(first?.Id);
        replay?.Id.ShouldBe(second?.Id);
        first.ShouldNotBeNull();
    }

    [Test]
    public async Task ReadAsync_WhenTheRunFinished_ShouldWriteTheProgressAndTheResponseAndCompleteTheSession()
    {
        var arranged = await ArrangeAsync(agentId: "bc-map-finished");
        Doubles.Api.ScriptStream([
            new("thought", "Looking at the code", null), new("action", "Edit src/App.cs", null), new("response", "Done: opened the pull request", null), Status("FINISHED")]);

        await ReadAsync(arranged);

        (await ActivitiesAsync(arranged)).ShouldBe(
            [("action", null, "Edit src/App.cs"), ("response", "Done: opened the pull request", null), ("thought", "Looking at the code", null)], ignoreOrder: true);
        (await SessionAsync(arranged)).ShouldBe(("completed", AgentEndReasons.Completed, null));
    }

    [Test]
    public async Task ReadAsync_WhenTheRunErrored_ShouldWriteTheErrorAndFailTheSessionAsAnAgentError()
    {
        var arranged = await ArrangeAsync(agentId: "bc-map-errored");
        Doubles.Api.ScriptStream([new("thought", "Trying the build", null), new("error", "The build failed", null), Status("ERROR")]);

        await ReadAsync(arranged);

        (await ActivitiesAsync(arranged)).ShouldBe([("error", "The build failed", null), ("thought", "Trying the build", null)], ignoreOrder: true);
        (await SessionAsync(arranged)).ShouldBe(("failed", AgentEndReasons.AgentError, "The build failed"));
    }

    [Test]
    public async Task ReadAsync_WhenTheRunFinishedAfterStopEndedTheSession_ShouldKeepTheCanceledStateAndWriteNothing()
    {
        var arranged = await ArrangeAsync(state: "canceled", agentId: "bc-map-stopped");
        Doubles.Api.ScriptStream([new("response", "Done", null), Status("FINISHED")]);

        await ReadAsync(arranged);

        (await SessionAsync(arranged)).State.ShouldBe("canceled");
        (await ActivitiesAsync(arranged)).ShouldBeEmpty();
        CallsFor(nameof(ICursorAgentsApi.StreamRunAsync), "bc-map-stopped").ShouldBeEmpty();
    }
}
