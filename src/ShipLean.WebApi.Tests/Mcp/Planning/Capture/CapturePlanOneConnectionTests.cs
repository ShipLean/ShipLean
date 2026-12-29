using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Plans;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Planning.Capture;

// capture_plan with a pool of one connection, in both units: reading the unit and the medians never asks for a second one.
[TestFixture]
public class CapturePlanOneConnectionTests : McpFixture
{
    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        var single = new NpgsqlConnectionStringBuilder(DatabaseServices.PinUtc(ConnectionString)) { MaxPoolSize = 1, Timeout = 3 };
        services.AddSingleton(NpgsqlDataSource.Create(single.ConnectionString));
    };

    [TestCase("points")]
    [TestCase("tokens")]
    public async Task CapturePlan_WhenPoolHasOneConnection_ShouldPreviewAndApply(string unit)
    {
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync("UPDATE project SET estimate_unit = @unit WHERE id = @id", new { unit, id = SeedIds.Projects.Ship });
        }
        Host.ActAs(SeedIds.Users.Joel);
        var arguments = PlanFixture.FeatureEditor.Arguments();
        arguments["project"] = "SHIP";
        arguments["feature"]!["title"] = $"One connection in {unit}";

        var preview = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "capture_plan", arguments.ToJsonString());
        preview.IsToolError().ShouldBeFalse(preview.Body);
        var apply = (JsonObject)arguments.DeepClone();
        apply["plan"] = preview.Structured().GetProperty("plan").GetString();
        var applied = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "capture_plan", apply.ToJsonString());

        applied.IsToolError().ShouldBeFalse(applied.Body);
    }
}
