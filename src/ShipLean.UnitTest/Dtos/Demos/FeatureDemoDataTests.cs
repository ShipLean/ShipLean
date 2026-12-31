using System.Text.Json.Nodes;
using ShipLean.Contracts.Demos;
using ShipLean.UnitTest.Dtos.Projects;

namespace ShipLean.UnitTest.Dtos.Demos;

[TestFixture]
public class FeatureDemoDataTests
{
    [TestCase("feature-demo-data.json", 3, 0)]
    [TestCase("feature-demo-data-over-limit.json", FeatureDemoCoverage.MaxFeatures, 2)]
    public void FeatureDemoData_WhenSerialised_ShouldMatchTheFixture(string file, int parts, int omitted)
    {
        var document = ProjectDtoFixture.Read("demos", file);

        ProjectDtoFixture.SurvivesRoundTrip<FeatureDemoData>(document).ShouldBeTrue();
        document["parts"]!.AsArray().Count.ShouldBe(parts);
        document["omittedFeatures"]!.AsArray().Count.ShouldBe(omitted);
        document["parts"]![0]!["key"]!.GetValue<string>().ShouldBe(document["feature"]!["key"]!.GetValue<string>());
    }
}
