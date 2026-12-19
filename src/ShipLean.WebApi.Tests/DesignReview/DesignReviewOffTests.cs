using System.Net;
using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Access;
using ShipLean.WebApi.Tests.DesignReview.Routes;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.DesignReview;

// W2-J3, API side: SHIP has Design on and design review off (C8). Every design review route answers design_review_disabled to a member.
[TestFixture]
public class DesignReviewOffRoutesTests : ApiFixture
{
    [OneTimeSetUp]
    public async Task TurnReviewOff()
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET design_review_enabled = false WHERE id = @id", new { id = SeedIds.Projects.Ship });
    }

    [Test]
    public async Task DesignReviewOff_EveryRouteShouldRefuse()
    {
        var rows = new DesignReviewSweepRows().Rows.ToList();
        rows.Count.ShouldBeGreaterThan(5);

        foreach (var row in rows)
        {
            using var response = await SweepCalls.SendAsync(Api, row);

            (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.DesignReviewDisabled, $"{row.Method} {row.RouteTemplate}");
        }
    }
}

// The same setting seen through MCP (D28): both tools stay listed and refuse, and planning_guide lists and serves no design part.
[TestFixture]
public class DesignReviewOffTests : McpFixture
{
    protected override bool WithProbeTools => false;

    [OneTimeSetUp]
    public async Task TurnReviewOff()
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET design_review_enabled = false WHERE id = @id", new { id = SeedIds.Projects.Ship });
    }

    [Test]
    public async Task DesignReviewOff_EveryToolShouldRefuse()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        var calls = new Dictionary<string, string>
        {
            ["design_review"] = """{"feature":"SHIP-104","name":"review.html"}""",
            ["reply_to_design"] = $$"""{"feature":"SHIP-104","name":"review.html","replies":[{"comment":"{{SeedIds.DesignReview.Comment}}","changed":true,"reply":"Done."}]}""",
        };

        foreach (var (tool, arguments) in calls)
        {
            var reply = await CallToolAsync(token, tool, arguments);

            reply.IsToolError().ShouldBeTrue(tool);
            reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.DesignReviewDisabled, tool);
        }
    }

    [Test]
    public async Task DesignReviewOff_PlanningGuideShouldListNoDesignPart()
    {
        var token = await TokenAsync(TestUser.Joel, ReadOnly);

        var guide = await CallToolAsync(token, "planning_guide", """{"part":"guide","project":"SHIP"}""");
        var work = await CallToolAsync(token, "planning_guide", """{"part":"work","project":"SHIP"}""");
        var design = await CallToolAsync(token, "planning_guide", """{"part":"design","project":"SHIP"}""");

        guide.Structured().GetProperty("parts").EnumerateArray().Select(p => p.GetString()).ShouldNotContain("design");
        work.Structured().GetProperty("markdown").GetString()!.ShouldNotContain("| **Design** |");
        design.IsToolError().ShouldBeTrue();
        design.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.DesignReviewDisabled);
    }
}
