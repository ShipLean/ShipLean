using Dapper;
using Npgsql;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Demos;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.AgentDispatch;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.FeatureDemos;

// A project of Joel's with sprints off and one finished Feature, for the Feature demo tools.
public abstract class FeatureDemoToolFixture : McpFixture
{
    protected const string BaseUrl = "https://planner.example.com";

    protected override bool WithProbeTools => false;

    [SetUp]
    public async Task SetTheBaseUrlAsync()
    {
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE instance_settings SET base_url = @BaseUrl", new { BaseUrl });
    }

    protected async Task<(FeatureDemoArranged Feature, string ProjectKey)> ArrangeAsync(NpgsqlConnection database)
    {
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api.ActingAs(TestUser.Joel), connection: false, repository: false);
        await database.ExecuteAsync("UPDATE project SET sprints_enabled = false WHERE id = @Id", new { arranged.Project.Id });
        var feature = await FeatureDemoRows.FinishedFeatureAsync(database, arranged.Project.Id);
        var projectKey = await database.QuerySingleAsync<string>("SELECT key FROM project WHERE id = @Id", new { arranged.Project.Id });
        return (feature, projectKey);
    }

    protected static async Task<string> ItemKeyAsync(NpgsqlConnection database, Guid projectId, string type)
    {
        var id = await new WorkItemBuilder(projectId).WithType(type).WithTitle($"A {type}").InsertAsync(database);
        return await database.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id });
    }
}
