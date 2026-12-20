using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.Instance.AgentConnections;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Rituals.Runs;

// A project of its own for one test of the run starter or Run now: Joel and Priya admins, Mei a member, Rituals on, a live agent
// connection, a repository and the base branch "develop". Kai is in no project.
internal static class RitualRunsArrange
{
    public const string RepoUrl = "https://github.com/example/widgets";
    public const string BaseBranch = "develop";

    public sealed record Arranged(Guid ProjectId, Guid ConnectionId);

    public static async Task<Arranged> ProjectAsync(NpgsqlConnection connection, ApiClient api, bool ritualsOn = true, bool withConnection = true, bool withRepository = true)
    {
        var project = await ArrangedProject.CreateAsync(
            connection, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Admin), (SeedIds.Users.Mei, ProjectRole.Member));
        await ProjectRituals.SetEnabledAsync(connection, project.Id, ritualsOn);
        var connectionId = await ConnectionAsync(api);
        await connection.ExecuteAsync(
            "UPDATE project SET agent_connection_id = @connectionId, repo_url = @repoUrl, repo_base_branch = @branch WHERE id = @id",
            new
            {
                connectionId = withConnection ? connectionId : (Guid?)null,
                repoUrl = withRepository ? RepoUrl : null,
                branch = BaseBranch,
                id = project.Id,
            });
        return new Arranged(project.Id, connectionId);
    }

    // A connection whose secret can be read, as Start agent needs: made through the API, as the instance settings do.
    public static async Task<Guid> ConnectionAsync(ApiClient api) => (await AgentConnectionsWire.CreateAsync(api, $"Relay {Guid.NewGuid():N}")).Connection.Id;

    public sealed record RunRow(string Outcome, string? Reason, Guid? AgentSessionId, Guid ActsAs, Guid? StartedBy, string Trigger, string ClaimedByHost);

    public static Task<RunRow> ReadRunAsync(NpgsqlConnection connection, Guid runId)
        => connection.QuerySingleAsync<RunRow>(
            "SELECT outcome, reason, agent_session_id AS AgentSessionId, acts_as AS ActsAs, started_by AS StartedBy, trigger, claimed_by_host AS ClaimedByHost FROM ritual_run WHERE id = @runId",
            new { runId });

    public static Task<int> CountRunsAsync(NpgsqlConnection connection, Guid ritualId)
        => connection.QuerySingleAsync<int>("SELECT count(*)::int FROM ritual_run WHERE ritual_id = @ritualId", new { ritualId });
}
