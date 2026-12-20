using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Design;

// SHIP with design review turned off (D28): design_review stays listed and refuses.
[TestFixture]
public class DesignReviewToolOffTests : McpFixture
{
    protected override bool WithProbeTools => false;

    [OneTimeSetUp]
    public async Task TurnReviewOff()
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET design_review_enabled = false WHERE id = @id", new { id = SeedIds.Projects.Ship });
    }

    [Test]
    public async Task DesignReviewTool_WhenOff_ShouldRefuse()
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "design_review", """{"feature":"SHIP-104","name":"review.html"}""");

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.DesignReviewDisabled);
    }
}
