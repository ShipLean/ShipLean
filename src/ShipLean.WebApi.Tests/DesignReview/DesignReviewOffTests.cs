using Dapper;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.DesignReview;

// W2-J3, MCP side (D28): SHIP has Design on and design review off (C8). Both design review tools stay listed.
// That they refuse, and that planning_guide serves no design part, is proven by Mcp/Design/DesignReviewToolOffTests,
// DesignReview/Results/ReplyToDesignToolOffTests and the PlanningGuideTests off cases; every route by Routes/DesignReviewOffTests.
[TestFixture]
public class DesignReviewOffTests : McpFixture
{
    [OneTimeSetUp]
    public async Task TurnReviewOff()
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET design_review_enabled = false WHERE id = @id", new { id = SeedIds.Projects.Ship });
    }

    [Test]
    public async Task DesignReviewOff_ToolsListShouldStillIncludeBothDesignTools()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var reply = await PostAsync(token, """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""");

        var names = reply.Json().GetProperty("result").GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("name").GetString()).ToList();
        names.ShouldContain("design_review");
        names.ShouldContain("reply_to_design");
    }
}
