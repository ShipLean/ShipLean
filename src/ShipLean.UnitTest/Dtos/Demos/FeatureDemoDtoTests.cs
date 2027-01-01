using System.Text.Json;
using System.Text.Json.Nodes;
using ShipLean.Application.Features.Demos.Feature;
using ShipLean.Application.Features.Demos.Feature.Runs;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos;
using ShipLean.TestSupport;
using ShipLean.UnitTest.Dtos.Projects;

namespace ShipLean.UnitTest.Dtos.Demos;

// The pinned Feature demo replies: they round-trip the DTO, and none of them shows data the rules can't give.
[TestFixture]
public class FeatureDemoDtoTests
{
    private static readonly string[] States =
    [
        "not-finished", "none", "waiting", "working", "failed", "before-reopen", "no-connection", "remaking", "requested", "requester-left", "remake-failed", "ready", "nested",
    ];

    private static readonly JsonSerializerOptions Options = ApiJson.CreateOptions();

    private static JsonNode Read(string state) => ProjectDtoFixture.Read("demos", $"feature-demo-{state}.json");

    [Test]
    public void Fixtures_WhenListed_ShouldAllBeChecked()
    {
        var files = Directory.GetFiles(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "demos"), "feature-demo-*.json")
            .Select(path => Path.GetFileNameWithoutExtension(path)["feature-demo-".Length..])
            // The filming data (FeatureDemoData) is another type, checked by FeatureDemoDataTests.
            .Where(state => state is not ("data" or "data-over-limit"));

        files.ShouldBe(States, ignoreOrder: true);
    }

    [TestCaseSource(nameof(States))]
    public void FeatureDemoDto_WhenSerialised_ShouldMatchEachFixture(string state)
    {
        var fixture = Read(state);

        var value = fixture.Deserialize<FeatureDemoDto>(Options);

        JsonNode.DeepEquals(fixture, JsonSerializer.SerializeToNode(value, Options)).ShouldBeTrue(state);
    }

    [TestCaseSource(nameof(States))]
    public void Fixtures_WhenCounted_ShouldAddUp(string state)
    {
        var demo = Read(state).Deserialize<FeatureDemoDto>(Options)!;

        var items = demo.Covered.Where(item => item.Type != ShipLean.Contracts.Refs.WorkItemTypeId.Feature).ToList();
        (demo.Total, demo.Closed).ShouldBe((items.Count, items.Count(item => item.State.Category == ShipLean.Contracts.Refs.StateCategory.Completed)));
        demo.Total.ShouldBe(6);
    }

    [Test]
    public void Fixtures_WhenBlockedByARule_ShouldSayItsWords()
    {
        var messages = new[] { "not-finished", "working", "no-connection", "waiting", "requester-left" }
            .Select(state => Read(state).Deserialize<FeatureDemoDto>(Options)!)
            .Select(demo => demo.Status == FeatureDemoStatus.Blocked ? $"{demo.Band.Headline} {demo.Band.Detail}" : demo.Actions.CreateBlockedMessage);

        messages.ShouldBe(
        [
            FeatureDemoEligibility.NotFinishedMessage, FeatureDemoEligibility.LiveSessionMessage, AgentStartMessages.For(AgentStartBlock.NoConnection),
            FeatureDemoGate.WaitingMessage, FeatureDemoGate.RequesterLeftMessage,
        ]);
    }
}
