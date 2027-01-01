using System.Text.Json;
using System.Text.Json.Nodes;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Design;
using ShipLean.TestSupport;
using Shouldly;

namespace ShipLean.UnitTest.Dtos.Design;

[TestFixture]
public class DesignDtoTests
{
    private static readonly JsonSerializerOptions Options = ApiJson.CreateOptions();

    [Test]
    public void DesignMockups_WhenRoundTripped_ShouldMatchTheFixture()
    {
        var fixture = Fixture("design-mockups.json");

        var value = fixture.Deserialize<DesignMockupsDto>(Options);

        JsonNode.DeepEquals(fixture, JsonSerializer.SerializeToNode(value, Options)).ShouldBeTrue();
    }

    [Test]
    public void FeatureMockups_WhenRoundTripped_ShouldMatchTheFixture()
    {
        var fixture = Fixture("feature-mockups.json");

        var populated = fixture["populated"].Deserialize<FeatureMockupsDto>(Options);
        var empty = fixture["empty"].Deserialize<FeatureMockupsDto>(Options);

        JsonNode.DeepEquals(fixture["populated"], JsonSerializer.SerializeToNode(populated, Options)).ShouldBeTrue();
        JsonNode.DeepEquals(fixture["empty"], JsonSerializer.SerializeToNode(empty, Options)).ShouldBeTrue();
    }

    [Test]
    public void MockupsDtos_WhenDemoIsSetOrNull_ShouldRoundTrip()
    {
        var list = Fixture("design-mockups.json");
        var features = Fixture("feature-mockups.json");

        var listed = list.Deserialize<DesignMockupsDto>(Options)!;
        var without = features["populated"].Deserialize<FeatureMockupsDto>(Options)!;
        var with = features["shipped"].Deserialize<FeatureMockupsDto>(Options)!;

        listed.Features.Select(f => f.Demo).ShouldBe([null, new FeatureDemoLinkDto("/p/SHIP/items/SHIP-105/demo", "4:12")]);
        (without.Demo, with.Demo).ShouldBe((null, new FeatureDemoLinkDto("/p/SHIP/items/SHIP-105/demo", "4:12")));
        JsonNode.DeepEquals(list, JsonSerializer.SerializeToNode(listed, Options)).ShouldBeTrue();
        JsonNode.DeepEquals(features["populated"], JsonSerializer.SerializeToNode(without, Options)).ShouldBeTrue();
        JsonNode.DeepEquals(features["shipped"], JsonSerializer.SerializeToNode(with, Options)).ShouldBeTrue();
    }

    [Test]
    public void MockupFrame_WhenRoundTripped_ShouldMatchTheFixture()
    {
        var fixture = Fixture("mockup-frame.json");

        var value = fixture.Deserialize<MockupFrameDto>(Options);

        JsonNode.DeepEquals(fixture, JsonSerializer.SerializeToNode(value, Options)).ShouldBeTrue();
    }

    [Test]
    public void ScreenMockupRequest_WhenRoundTripped_ShouldMatchTheFixture()
    {
        var fixture = Fixture("screen-mockup-request.json");

        var on = fixture["on"].Deserialize<ScreenMockupRequest>(Options);
        var off = fixture["off"].Deserialize<ScreenMockupRequest>(Options);

        JsonNode.DeepEquals(fixture["on"], JsonSerializer.SerializeToNode(on, Options)).ShouldBeTrue();
        JsonNode.DeepEquals(fixture["off"], JsonSerializer.SerializeToNode(off, Options)).ShouldBeTrue();
    }

    [Test]
    public void MockupLabel_WhenRoundTripped_ShouldMatchTheFixture()
    {
        var fixture = Fixture("mockup-labels.json");

        var value = fixture.Deserialize<List<MockupLabel>>(Options);

        value.ShouldBe([MockupLabel.Proposed, MockupLabel.InProgress, MockupLabel.Shipped, MockupLabel.Dropped]);
        JsonNode.DeepEquals(fixture, JsonSerializer.SerializeToNode(value, Options)).ShouldBeTrue();
    }

    [Test]
    public void DesignSystem_WhenRoundTripped_ShouldMatchTheFixture()
    {
        var fixture = Fixture("design-system.json");

        var value = fixture.Deserialize<DesignSystemDto>(Options);

        JsonNode.DeepEquals(fixture, JsonSerializer.SerializeToNode(value, Options)).ShouldBeTrue();
    }

    [Test]
    public void DesignSystemNone_WhenRoundTripped_ShouldMatchTheFixture()
    {
        var fixture = Fixture("design-system-none.json");

        var value = fixture.Deserialize<DesignSystemDto>(Options);

        JsonNode.DeepEquals(fixture, JsonSerializer.SerializeToNode(value, Options)).ShouldBeTrue();
    }

    [Test]
    public void DesignCheckStory_WhenSerialized_ShouldUseCamelCase()
    {
        var json = JsonSerializer.Serialize(new DesignCheckStoryDto("AUR-12"), Options);

        json.ShouldBe("{\"key\":\"AUR-12\"}");
    }

    private static JsonNode Fixture(string file)
        => JsonNode.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "design", file)))!;
}
