using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.Design;
using ShipLean.Contracts.Design;
using ShipLean.TestSupport;

namespace ShipLean.WebApi.Tests.Design;

// A project's design system row for the story and tool tests: DS2, with check 2.3 failing, read from acme/aurora at one commit.
internal static class DesignCheckStoryRows
{
    public const string RepoUrl = "https://github.com/acme/aurora";
    public const string Sha = "0123abcd0123abcd0123abcd0123abcd0123abcd";

    public static DesignReading Reading(string? readme = "# Aurora\n\nUse the tokens.", string failing = "No dark picture for screens/home.png")
    {
        var checks = DesignCheckCatalogue.All.Select(c => new DesignCheckResult(c.Id, c.Id == "2.3" ? DesignCheckState.Fail : DesignCheckState.Pass, c.Id == "2.3" ? failing : "ok")).ToList();
        var role = new DesignRoleDto("brand", "The brand colour", false, "--brand", "#0a5", "#3d8", true, null, null, null, null, null, null);
        var scales = new DesignScalesDto([new("--text-md", "1rem", 16)], [new("--space-2", "8px", 8)], [new("--radius-1", "4px", 4)], [new("--shadow-1", "0 1px 2px #000", null)]);
        return new DesignReading(
            "Aurora", "calm", 2, 2, [role], scales, "Inter", "Fira Code", [new("mark", "design/logo/mark.svg", "data:image/svg+xml;base64,PHN2Zy8+")], checks,
            "design/tokens.css", ":root { --brand: #0a5; }", readme is null ? null : "design/README.md", readme, ["design/screens"]);
    }

    public static async Task SaveAsync(IServiceProvider services, Guid projectId, DesignSystemStatus status, DesignReading? reading, string? problem = null)
    {
        var now = TimeProvider.System.GetUtcNow();
        var row = new DesignSystemRow(
            projectId, RepoUrl, "main", status, problem, problem is null ? null : Sha, Sha, reading is null ? null : Sha, now.AddDays(-2), now.AddMinutes(-4), reading,
            reading is null ? null : DesignRules.Version, now.AddMinutes(6), null);
        await services.GetRequiredService<DesignSystemRows>().SaveAsync(row);
    }

    public static async Task SetRepositoryAsync(NpgsqlConnection connection, Guid projectId, string? repoUrl)
        => await connection.ExecuteAsync("UPDATE project SET repo_url = @repoUrl WHERE id = @projectId", new { projectId, repoUrl });
}
