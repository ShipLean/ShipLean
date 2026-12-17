using System.Text.Json;
using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Design;

// SHIP with Design turned off (D28): design_mockups says so, and mark_attachment still marks.
[TestFixture]
public class DesignOffMcpTests : McpFixture
{
    protected override bool WithProbeTools => false;

    [OneTimeSetUp]
    public async Task TurnDesignOff()
    {
        await using var connection = await OpenDatabaseAsync();
        await ProjectDesign.SetEnabledAsync(connection, SeedIds.Projects.Ship, enabled: false);
    }

    [Test]
    public async Task DesignMockups_WhenDesignOff_ShouldBeDesignDisabled()
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "design_mockups", """{"project":"SHIP"}""");

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.DesignDisabled);
    }

    [Test]
    public async Task MarkAttachment_WhenDesignOff_ShouldStillMark()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        await using var connection = await OpenDatabaseAsync();
        var id = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").WithTitle("Design off").InsertAsync(connection);
        var key = await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id });
        var png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";
        (await CallToolAsync(token, "attach_file", $$"""{"feature":"{{key}}","name":"o.png","content_type":"image/png","base64":"{{png}}"}""")).IsToolError().ShouldBeFalse();

        var reply = await CallToolAsync(token, "mark_attachment", $$"""{"item":"{{key}}","names":["o.png"],"screen_mockup":true}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        reply.Structured().GetProperty("results")[0].GetProperty("status").GetString().ShouldBe("marked");
    }
}
