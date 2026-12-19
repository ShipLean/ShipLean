using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.DesignReview.Results;

// SHIP with design review turned off (D28): reply_to_design stays listed and refuses.
[TestFixture]
public class ReplyToDesignToolOffTests : McpFixture
{
    protected override bool WithProbeTools => false;

    [OneTimeSetUp]
    public async Task TurnReviewOff()
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET design_review_enabled = false WHERE id = @id", new { id = SeedIds.Projects.Ship });
    }

    [Test]
    public async Task ReplyToDesign_WhenOff_ShouldRefuse()
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "reply_to_design", $$"""{"feature":"SHIP-104","name":"review.html","replies":[{"comment":"{{SeedIds.DesignReview.Comment}}","changed":true,"reply":"Done."}]}""");

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.DesignReviewDisabled);
    }
}
