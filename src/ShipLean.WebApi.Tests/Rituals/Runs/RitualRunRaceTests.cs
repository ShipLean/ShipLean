using System.Data.Common;
using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ShipLean.Application.Features.Rituals.Runs;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Rituals;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Rituals.Runs;

// Another start takes the ritual's slot between the check and the insert: the sessions answer null after a live session appeared. The starter
// writes the run as skipped for what that session is doing, and Run now answers a conflict, never a server error.
[TestFixture]
public class RitualRunRaceTests : ApiFixture
{
    private static readonly DateTimeOffset Due = new(2030, 3, 4, 19, 0, 0, TimeSpan.Zero);

    private LosingRitualSessions Sessions { get; } = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.Replace(ServiceDescriptor.Singleton<IRitualSessions>(Sessions));

    private sealed class LosingRitualSessions : IRitualSessions
    {
        public Func<RitualSessionStart, Task> Race { get; set; } = _ => Task.CompletedTask;

        public async Task<Guid?> StartAsync(DbTransaction transaction, RitualSessionStart start, CancellationToken cancellationToken)
        {
            await Race(start);
            return null;
        }

        public Task<bool> ReplyAsync(Guid sessionId, Guid userId, string text, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> StopAsync(Guid sessionId, Guid userId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private async Task<(RitualRunsArrange.Arranged Project, Guid Ritual)> ArrangeAsync(string winnerState)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await RitualRunsArrange.ProjectAsync(connection, Api);
        var ritual = await new RitualSeeds(project.ProjectId).InsertAsync(connection);
        Sessions.Race = async start =>
        {
            await using var other = await OpenDatabaseAsync();
            await AgentSessionSeeds.ForRitual(start.RitualId, start.ConnectionId).WithState(winnerState).InsertAsync(other);
        };
        return (project, ritual);
    }

    [TestCase("working", RitualRunReason.StillRunning)]
    [TestCase("inputRequired", RitualRunReason.WaitingForAnswer)]
    public async Task Start_WhenAnotherStartWonTheSlot_ShouldWriteASkippedRunForWhatTheLiveSessionIsDoing(string winnerState, RitualRunReason expected)
    {
        var (project, ritual) = await ArrangeAsync(winnerState);
        await using var scope = Host.Services.CreateAsyncScope();
        await using var connection = await scope.ServiceProvider.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var started = await scope.ServiceProvider.GetRequiredService<IRitualRunStarter>().StartAsync(transaction, new RitualRunRequest(ritual, RitualRunTrigger.Schedule, Due, null), default);
        await transaction.CommitAsync();

        await using var read = await OpenDatabaseAsync();
        var row = await RitualRunsArrange.ReadRunAsync(read, started.RunId);
        (started.Outcome, started.Reason, started.SessionId, row.Outcome, row.AgentSessionId).ShouldBe((RitualRunOutcome.Skipped, expected, null, "skipped", null));
        project.ProjectId.ShouldBe(started.ProjectId);
    }

    [Test]
    public async Task RunNow_WhenAScheduledRunTakesTheSlotAtTheSameMoment_ShouldBeAConflictNotAServerError()
    {
        var (project, ritual) = await ArrangeAsync("working");

        using var response = await Api.PostJsonAsync($"api/projects/{project.ProjectId}/rituals/{ritual}/run-now");

        var body = await response.Content.ReadAsStringAsync();
        await using var connection = await OpenDatabaseAsync();
        (response.StatusCode, body.Contains(ApiErrorCodes.Conflict, StringComparison.Ordinal), body.Contains("already running", StringComparison.Ordinal), await RitualRunsArrange.CountRunsAsync(connection, ritual))
            .ShouldBe((HttpStatusCode.Conflict, true, true, 0));
    }
}
