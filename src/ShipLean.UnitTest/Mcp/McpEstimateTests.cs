using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.WebApi.Features.Mcp;

namespace ShipLean.UnitTest.Mcp;

[TestFixture]
public class McpEstimateTests
{
    [Test]
    public void From_WhenOwnEstimate_ShouldShowItOverTheSum()
    {
        McpEstimate.From(new TokenEstimateDto(600_000, 750_000, 600_000, 0, false))
            .ShouldBe(new McpEstimate(600_000, "600k", true, 0));
    }

    [Test]
    public void From_WhenOnlyASum_ShouldMarkIt()
    {
        McpEstimate.From(new TokenEstimateDto(null, 590_000, 590_000, 1, false))
            .ShouldBe(new McpEstimate(590_000, "Σ590k", false, 1));
    }

    [Test]
    public void From_WhenNothingEstimated_ShouldSaySoWithoutZero()
    {
        McpEstimate.From(new TokenEstimateDto(null, null, 0, 2, false))
            .ShouldBe(new McpEstimate(null, "?", false, 2));
    }

    [Test]
    public void From_WhenPointsProject_ShouldBeNull()
    {
        McpEstimate.From(null).ShouldBeNull();
    }
}
