using Dapper;
using ShipLean.Application.Database;
using ShipLean.Contracts.Projects;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.Sprints.Setting;

// db/migrations/202612301200_sprints_enabled.sql on projects that were there before it. The class takes the column away and puts it back, so it has a database of its own.
[TestFixture]
public class SprintsSettingMigrationTests : ApiFixture
{
    private const string Script = "202612301200_sprints_enabled.sql";

    [Test]
    public async Task GetProjects_WhenProjectPredatesTheSetting_ShouldHaveSprintsEnabled()
    {
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync("ALTER TABLE project DROP COLUMN sprints_enabled");
            await database.ExecuteAsync(ReadScript());
        }

        var projects = await Api.GetAsync<List<ProjectSummaryDto>>("api/projects");

        projects.ShouldNotBeEmpty();
        projects.ShouldAllBe(p => p.SprintsEnabled);
    }

    private static string ReadScript()
    {
        var assembly = typeof(DatabaseScripts).Assembly;
        var resource = assembly.GetManifestResourceNames().Single(n => n.EndsWith(Script, StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!);
        return reader.ReadToEnd();
    }
}
