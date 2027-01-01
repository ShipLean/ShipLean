using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Findings;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Findings.View;

// A project of its own with Findings on, Joel a member, and its view read over the API.
public abstract class FindingsViewFixture : ApiFixture
{
    private protected sealed record Arranged(NpgsqlConnection Connection, Guid ProjectId, FindingRows Rows) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Connection.DisposeAsync();
    }

    private protected async Task<Arranged> ArrangeAsync(string? appName = null)
    {
        var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Member));
        await ProjectFindings.SetEnabledAsync(connection, project.Id, appName ?? $"App {project.Key}");
        return new Arranged(connection, project.Id, new FindingRows(connection, project.Id));
    }

    private protected static string Url(Arranged project, string? installation = null)
        => $"/api/projects/{project.ProjectId}/findings"
            + (installation is null ? "" : $"?installation={Uri.EscapeDataString(installation)}");

    private protected Task<FindingsViewDto> ViewAsync(Arranged project, string? installation = null)
        => Api.GetJsonAsync<FindingsViewDto>(Url(project, installation));

    private protected static DateTimeOffset DaysAgo(double days) => TimeProvider.System.GetUtcNow().AddDays(-days);
}
