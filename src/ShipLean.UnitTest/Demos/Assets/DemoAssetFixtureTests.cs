using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.UnitTest.Dtos.Projects;

namespace ShipLean.UnitTest.Demos.Assets;

// The three pinned files the server and the client both build against survive a round trip through the API's own serializer settings.
[TestFixture]
public class DemoAssetFixtureTests
{
    [Test]
    public void DemoAssetsDto_WhenDemoAssetsFixtureRoundTripped_ShouldMatchTheFixture()
    {
        ProjectDtoFixture.SurvivesRoundTrip<DemoAssetsDto>(ProjectDtoFixture.Read("demos", "demo-assets.json")).ShouldBeTrue();
    }

    [Test]
    public void ProjectDemoSettingsDto_WhenSettingsFixtureRoundTripped_ShouldMatchTheFixture()
    {
        ProjectDtoFixture.SurvivesRoundTrip<ProjectDemoSettingsDto>(ProjectDtoFixture.Read("demos", "project-demo-settings.json")).ShouldBeTrue();
    }

    [Test]
    public void ProjectDemoSettingsDto_WhenBrandedSettingsFixtureRoundTripped_ShouldMatchTheFixture()
    {
        ProjectDtoFixture.SurvivesRoundTrip<ProjectDemoSettingsDto>(ProjectDtoFixture.Read("demos", "project-demo-settings-branded.json")).ShouldBeTrue();
    }

    // The check can see a difference: a property the type doesn't have is dropped by the round trip.
    [Test]
    public void SurvivesRoundTrip_WhenTheFixtureHasAnExtraProperty_ShouldBeFalse()
    {
        var document = ProjectDtoFixture.Read("demos", "demo-assets.json");
        document["assets"]![0]!["extra"] = "not in the type";

        ProjectDtoFixture.SurvivesRoundTrip<DemoAssetsDto>(document).ShouldBeFalse();
    }
}
