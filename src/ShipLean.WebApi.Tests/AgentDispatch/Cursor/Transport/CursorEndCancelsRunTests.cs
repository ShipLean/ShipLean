using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Transport;

// D28: when ShipLean ends a session for its own reasons, a run Cursor still reports live is cancelled before the agent is archived, so an agent
// ShipLean has given up on does not keep running. A finished run, a run Cursor no longer knows and a cancel that finds nothing to cancel never stop the archive.
[TestFixture]
internal class CursorEndCancelsRunTests : CursorTransportFixture
{
    private const string Cancel = nameof(ICursorAgentsApi.CancelRunAsync);
    private const string Archive = nameof(ICursorAgentsApi.ArchiveAsync);
    private const string GetRun = nameof(ICursorAgentsApi.GetRunAsync);

    private async Task<(AgentEndedSession Ended, string AgentId)> ArrangeEndedAsync(string agentId, string? runId = "run-1")
    {
        var arranged = await ArrangeAsync(state: "failed", externalAgentId: agentId, externalRunId: runId);
        return (new AgentEndedSession(arranged.SessionId, arranged.ConnectionId, agentId, runId, "failed"), agentId);
    }

    [Test]
    public async Task SessionEndedAsync_WhenCursorStillReportsTheRunLive_ShouldCancelItBeforeArchiving()
    {
        var (ended, agentId) = await ArrangeEndedAsync("bc-d28-running");
        Doubles.Api.Script(GetRun, new CursorRun("RUNNING", null));

        await Transport.SessionEndedAsync(ended, CancellationToken.None);

        CallOrder(agentId).ShouldBe([GetRun, Cancel, Archive]);
        CallsFor(Cancel, agentId).ShouldHaveSingleItem().Arguments[1].ShouldBe("run-1");
    }

    [TestCase("FINISHED")]
    [TestCase("ERROR")]
    [TestCase("CANCELLED")]
    public async Task SessionEndedAsync_WhenCursorReportsTheRunTerminal_ShouldOnlyArchive(string status)
    {
        var (ended, agentId) = await ArrangeEndedAsync($"bc-d28-{status}");
        Doubles.Api.Script(GetRun, new CursorRun(status, null));

        await Transport.SessionEndedAsync(ended, CancellationToken.None);

        CallOrder(agentId).ShouldBe([GetRun, Archive]);
    }

    [Test]
    public async Task SessionEndedAsync_WhenCursorNoLongerKnowsTheRun_ShouldOnlyArchive()
    {
        var (ended, agentId) = await ArrangeEndedAsync("bc-d28-gone");
        Doubles.Api.Script(GetRun, new CursorApiException(404, "no run", CursorRefusalKind.Other));

        await Transport.SessionEndedAsync(ended, CancellationToken.None);

        CallOrder(agentId).ShouldBe([GetRun, Archive]);
    }

    [Test]
    public async Task SessionEndedAsync_WhenTheCancelFindsTheRunAlreadyOver_ShouldStillArchive()
    {
        var (ended, agentId) = await ArrangeEndedAsync("bc-d28-conflict");
        Doubles.Api.Script(GetRun, new CursorRun("RUNNING", null));
        Doubles.Api.Script(Cancel, new CursorApiException(409, "already finished", CursorRefusalKind.Duplicate));

        await Transport.SessionEndedAsync(ended, CancellationToken.None);

        CallOrder(agentId).ShouldBe([GetRun, Cancel, Archive]);
    }

    [Test]
    public async Task SessionEndedAsync_WhenTheSessionNeverHadARun_ShouldArchiveWithoutAskingAboutOne()
    {
        var (ended, agentId) = await ArrangeEndedAsync("bc-d28-norun", runId: null);

        await Transport.SessionEndedAsync(ended, CancellationToken.None);

        CallOrder(agentId).ShouldBe([Archive]);
    }

    [Test]
    public async Task SessionEndedAsync_WhenTheHookRunsTwiceOnALiveRun_ShouldNotThrow()
    {
        var (ended, agentId) = await ArrangeEndedAsync("bc-d28-twice");
        Doubles.Api.Script(GetRun, new CursorRun("RUNNING", null));
        await Transport.SessionEndedAsync(ended, CancellationToken.None);
        Doubles.Api.Script(Cancel, new CursorApiException(409, "already cancelled", CursorRefusalKind.Duplicate));
        Doubles.Api.Script(Archive, new CursorApiException(409, "already archived", CursorRefusalKind.Duplicate));

        await Transport.SessionEndedAsync(ended, CancellationToken.None);

        CallsFor(Archive, agentId).Count.ShouldBe(2);
    }

    [Test]
    public async Task SessionEndedAsync_WhenCursorCannotSayWhetherTheRunIsLive_ShouldCancelAndStillArchive()
    {
        var (ended, agentId) = await ArrangeEndedAsync("bc-d28-getrun500");
        Doubles.Api.Script(GetRun, new CursorApiException(500, "boom", CursorRefusalKind.Other));

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() => Transport.SessionEndedAsync(ended, CancellationToken.None));

        CallOrder(agentId).ShouldBe([GetRun, Cancel, Archive]);
        thrown.Message.ShouldContain("check the run");
    }

    [Test]
    public async Task SessionEndedAsync_WhenTheCancelFails_ShouldStillArchiveAndNameTheCancelWithoutSecrets()
    {
        var (ended, agentId) = await ArrangeEndedAsync("bc-d28-cancel500");
        Doubles.Api.Script(GetRun, new CursorRun("RUNNING", null));
        Doubles.Api.Script(Cancel, new CursorApiException(500, $"boom {CursorDispatchArrange.ApiKey}", CursorRefusalKind.Other));

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() => Transport.SessionEndedAsync(ended, CancellationToken.None));

        CallOrder(agentId).ShouldBe([GetRun, Cancel, Archive]);
        thrown.Message.ShouldContain("cancel the run");
        thrown.Message.ShouldNotContain(CursorDispatchArrange.ApiKey);
    }
}
