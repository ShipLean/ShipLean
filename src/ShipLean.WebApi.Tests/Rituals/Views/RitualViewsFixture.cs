using System.Net;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Rituals;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Rituals;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Rituals.Views;

// The base of the views tests: the real views service over HTTP, with the session and schedule services replaced by their fakes, and a
// project of its own for every test (Joel and Priya admins, Mei a member, Rituals on, a live agent connection).
public abstract class RitualViewsFixture : ApiFixture
{
    protected FakeRitualSessions Sessions { get; } = new();

    protected FakeRitualSessionReads Reads { get; } = new();

    protected FakeRitualSchedules Schedules { get; } = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.Replace(ServiceDescriptor.Singleton<IRitualSessions>(Sessions));
        services.Replace(ServiceDescriptor.Singleton<IRitualSessionReads>(Reads));
        services.Replace(ServiceDescriptor.Singleton<IRitualSchedules>(Schedules));
    };

    public sealed record Arranged(Guid ProjectId, Guid ConnectionId, string ConnectionName);

    protected async Task<Arranged> ArrangeAsync(bool withConnection = true)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Admin), (SeedIds.Users.Mei, ProjectRole.Member));
        await ProjectRituals.SetEnabledAsync(connection, project.Id);
        var connectionId = await AgentSessionSeeds.InsertConnectionAsync(connection);
        if (withConnection)
        {
            await connection.ExecuteAsync("UPDATE project SET agent_connection_id = @connectionId WHERE id = @id", new { connectionId, id = project.Id });
        }

        var name = await connection.QuerySingleAsync<string>("SELECT name FROM agent_connection WHERE id = @connectionId", new { connectionId });
        return new Arranged(project.Id, connectionId, name);
    }

    protected static string Url(Guid projectId, string path = "") => $"api/projects/{projectId}/rituals{path}";

    protected static async Task<JsonNode> ReadAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonNode.Parse(text)!;
    }

    protected async Task<JsonNode> GetAsync(string url, ApiClient? api = null)
    {
        using var response = await (api ?? Api).GetAsync(url);
        return await ReadAsync(response);
    }

    // The runs of one ritual as the API lists them, newest first.
    protected async Task<JsonArray> RunsAsync(Guid projectId, Guid ritualId, ApiClient? api = null)
        => (await GetAsync(Url(projectId, $"/{ritualId}/runs"), api))["runs"]!.AsArray();

    protected static async Task<Guid> RitualAsync(NpgsqlConnection connection, Guid projectId, string name = "Nightly check")
        => await new RitualSeeds(projectId).WithName(name).InsertAsync(connection);

    protected static Task AddActivityAsync(NpgsqlConnection connection, Guid sessionId, string type, string? body, DateTimeOffset at, string? action = null, string? parameter = null)
        => connection.ExecuteAsync(
            "INSERT INTO agent_activity (id, session_id, type, body, action, parameter, created_at) VALUES (@id, @sessionId, @type, @body, @action, @parameter, @at)",
            new { id = Guid.CreateVersion7(), sessionId, type, body, action, parameter, at = at.ToUniversalTime() });

    // The `prompted` delivery Stop queues, which is where the person who stopped a session is recorded.
    protected static Task AddStopDeliveryAsync(NpgsqlConnection connection, Guid sessionId, string personName)
        => connection.ExecuteAsync(
            """
            INSERT INTO agent_delivery (id, session_id, seq, action, body, next_attempt_at, status, created_at)
            VALUES (@id, @sessionId, 2, 'prompted', jsonb_build_object('agentActivity', jsonb_build_object('signal', 'stop', 'user', jsonb_build_object('name', @personName::text))), now(), 'sent', now())
            """,
            new { id = Guid.NewGuid(), sessionId, personName });

    protected static string Clock(DateTimeOffset value, string zoneId) =>
        TimeZoneInfo.ConvertTime(value, TimeZoneInfo.FindSystemTimeZoneById(zoneId)).ToString("ddd d MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture);

    protected static string TimeOf(DateTimeOffset value, string zoneId) =>
        TimeZoneInfo.ConvertTime(value, TimeZoneInfo.FindSystemTimeZoneById(zoneId)).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
}
