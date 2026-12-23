using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Retros;

// Projects for the tests that need two of them. A key has three letters where ArrangedProject draws four, so two projects of one test can never draw the same one.
internal static class CrossProjectArrangement
{
    private static int _keys;

    public static async Task<(ArrangedProject Project, string Key)> ProjectAsync(NpgsqlConnection connection, params (Guid UserId, ProjectRole Role)[] members)
    {
        var project = await ArrangedProject.CreateAsync(connection, members);
        return (project, await RekeyAsync(connection, project.Id));
    }

    // Before any work item is inserted: an item's key is stored from its project's.
    public static async Task<string> RekeyAsync(NpgsqlConnection connection, Guid projectId)
    {
        var number = Interlocked.Increment(ref _keys);
        var key = $"Q{(char)('A' + number / 26)}{(char)('A' + number % 26)}";
        await connection.ExecuteAsync("UPDATE project SET key = @key WHERE id = @projectId", new { key, projectId });
        return key;
    }
}
