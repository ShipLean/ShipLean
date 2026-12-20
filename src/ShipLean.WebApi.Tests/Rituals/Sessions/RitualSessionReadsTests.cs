using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Rituals.Sessions;

// IRitualSessionReads: a ritual's session as the Agent panel draws it, with the same visibility rules (AgentSessionVisibility).
[TestFixture]
public class RitualSessionReadsTests : ApiFixture
{
    private const string Detail = "relay-host.internal:8443 refused the connection";

    private async Task<AgentSessionDto?> ReadAsync(Guid sessionId, ProjectRole role)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IRitualSessionReads>().ReadAsync(sessionId, role, CancellationToken.None);
    }

    private static async Task<(Guid Ritual, Guid Relay)> ArrangeRitualAsync(NpgsqlConnection database)
        => (await new RitualSeeds(SeedIds.Projects.Ship).InsertAsync(database), await AgentSessionSeeds.InsertConnectionAsync(database));

    private static async Task InsertAttemptAsync(NpgsqlConnection database, Guid session, Guid relay)
    {
        var delivery = await AgentDeliveryAttemptRows.InsertDeliveryAsync(database, session);
        await AgentDeliveryAttemptRows.InsertAsync(
            database, new AgentDeliveryAttemptCreate(delivery, relay, 1, TimeProvider.System.GetUtcNow().AddMinutes(-2), 503, null, 800, null));
    }

    private static async Task<Guid> ArrangeDeliveryFailedAsync(NpgsqlConnection database)
    {
        var (ritual, relay) = await ArrangeRitualAsync(database);
        var session = await AgentSessionSeeds.ForRitual(ritual, relay).WithState("failed").WithEndReason(AgentEndReasons.DeliveryFailed).WithEndDetail(Detail)
            .InsertAsync(database);
        await InsertAttemptAsync(database, session, relay);
        return session;
    }

    [Test]
    public async Task Read_WhenAnAdminReadsAnEndedSession_ShouldShowTheEndDetailAndTheDeliveryAttempts()
    {
        await using var database = await OpenDatabaseAsync();
        var session = await ArrangeDeliveryFailedAsync(database);

        var read = await ReadAsync(session, ProjectRole.Admin);

        read.ShouldNotBeNull();
        read.Live.ShouldBeFalse();
        read.EndReason.ShouldBe(AgentEndReasons.DeliveryFailed);
        read.EndDetail.ShouldBe(Detail);
        read.Deliveries.Count.ShouldBe(1);
    }

    [Test]
    public async Task Read_WhenAMemberReadsAnEndedSession_ShouldShowTheEndTextButNoDetailAndNoDeliveryAttempts()
    {
        await using var database = await OpenDatabaseAsync();
        var session = await ArrangeDeliveryFailedAsync(database);

        var read = await ReadAsync(session, ProjectRole.Member);

        read.ShouldNotBeNull();
        read.EndReason.ShouldBe(AgentEndReasons.DeliveryFailed);
        read.EndText.ShouldBe(AgentEndText.For(AgentEndReasons.DeliveryFailed, null));
        read.EndDetail.ShouldBeNull();
        read.Deliveries.ShouldBeEmpty();
    }

    [TestCase(ProjectRole.Admin)]
    [TestCase(ProjectRole.Member)]
    public async Task Read_WhenTheSessionIsLive_ShouldShowNoEndAndNoDeliveryAttemptsToAnyRole(ProjectRole role)
    {
        await using var database = await OpenDatabaseAsync();
        var (ritual, relay) = await ArrangeRitualAsync(database);
        var session = await AgentSessionSeeds.ForRitual(ritual, relay).WithState("inputRequired").InsertAsync(database);
        await InsertAttemptAsync(database, session, relay);
        await database.ExecuteAsync(
            "INSERT INTO agent_activity (id, session_id, type, body, created_at) VALUES (gen_random_uuid(), @session, 'elicitation', 'Is 3.2 released?', now())", new { session });

        var read = await ReadAsync(session, role);

        read.ShouldNotBeNull();
        read.Live.ShouldBeTrue();
        read.State.ShouldBe("inputRequired");
        (read.EndReason, read.EndText, read.EndDetail, read.EndedLabel).ShouldBe((null, null, null, null));
        read.Deliveries.ShouldBeEmpty();
        read.Activities.ShouldHaveSingleItem().Body.ShouldBe("Is 3.2 released?");
    }

    [Test]
    public async Task Read_WhenTheSessionBelongsToAWorkItem_ShouldBeNull()
    {
        await using var database = await OpenDatabaseAsync();
        var item = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("task").InsertAsync(database);
        var session = await new AgentSessionSeeds(item, await AgentSessionSeeds.InsertConnectionAsync(database)).InsertAsync(database);

        var read = await ReadAsync(session, ProjectRole.Admin);

        read.ShouldBeNull();
    }

    [Test]
    public async Task Read_WhenTheSessionIsUnknown_ShouldBeNull()
    {
        var read = await ReadAsync(Guid.NewGuid(), ProjectRole.Admin);

        read.ShouldBeNull();
    }
}
