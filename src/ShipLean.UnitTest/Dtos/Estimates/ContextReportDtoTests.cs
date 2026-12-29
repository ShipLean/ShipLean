using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.UnitTest.Dtos.Projects;
using System.Text.Json.Nodes;

namespace ShipLean.UnitTest.Dtos.Estimates;

[TestFixture]
public class ContextReportDtoTests
{
    [TestCase("""{ "usedK": 140, "startK": 43, "measured": true, "compactions": 1 }""")]
    [TestCase("""{ "usedK": 60, "startK": null, "measured": false, "compactions": null }""")]
    public void ContextReport_WhenRoundTripped_ShouldKeepEveryProperty(string json)
    {
        ProjectDtoFixture.SurvivesRoundTrip<ContextReport>(JsonNode.Parse(json)!).ShouldBeTrue();
    }

    [Test]
    public void RoleMedian_WhenRoundTripped_ShouldKeepEveryProperty()
    {
        ProjectDtoFixture.SurvivesRoundTrip<RoleMedian>(JsonNode.Parse("""{ "medianK": 96, "tasks": 30 }""")!).ShouldBeTrue();
    }
}
