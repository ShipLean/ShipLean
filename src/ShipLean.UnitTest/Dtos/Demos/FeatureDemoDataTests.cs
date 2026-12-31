using System.Text.Json;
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

    [TestCase("feature-demo-data.json")]
    [TestCase("feature-demo-data-over-limit.json")]
    public void FeatureDemoData_WhenReadFromTheFixture_ShouldAddUp(string file)
    {
        var data = ProjectDtoFixture.Read("demos", file).Deserialize<FeatureDemoData>(JsonSerializerOptions.Web)!;

        var stories = data.Parts.SelectMany(part => part.Stories).Select(story => story.Key).ToList();
        stories.ShouldNotBeEmpty();
        stories.ShouldBeUnique();
        Points(data.Retro).ShouldNotBeEmpty();
        data.Parts.SelectMany(part => Points(part.Retro)).ShouldNotBeEmpty();
        data.Parts.Select(part => part.Retro).Prepend(data.Retro).SelectMany(Points).ShouldBeUnique();
        data.Truncated.ShouldBe(data.OmittedFeatures.Count > 0);
        var delays = data.Parts.SelectMany(part => part.Delays).ToList();
        data.DelaySummary.Total.ShouldBe(delays.Count);
        data.DelaySummary.Explained.ShouldBe(delays.Count(delay => delay is { Cause: not null, ProposedChange: not null }));
    }

    private static IEnumerable<string> Points(SprintDemoRetroData retro)
        => new[] { retro.WentWell, retro.WentBadly, retro.Improve, retro.NotInPlan }.SelectMany(points => points).Select(point => point.Text);
}
