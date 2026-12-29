using System.Text.Json;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Retros.Analysis;
using ShipLean.WebApi.Features.Mcp.Tools.Retros.Analysis;

namespace ShipLean.UnitTest.Delays;

// The names an agent reads and sends for big delays.
[TestFixture]
public class DelayShapesTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static string RoundTrip<T>(string json) => JsonSerializer.Serialize(JsonSerializer.Deserialize<T>(json, Json), Json);

    [Test]
    public void RetroAnalysisDelayInput_WhenRoundTripped_ShouldKeepTheContractNames()
    {
        const string json = """{"feature":"SHIP-1","kind":"blocked","cause_ref":"slow-merge","cause":"c","evidence":"e","proposed_change":"p","action":"SHIP-2"}""";

        RoundTrip<RetroAnalysisDelayInput>(json).ShouldBe(json);
    }

    [Test]
    public void RetroExportDelay_WhenRoundTripped_ShouldKeepTheContractNames()
    {
        const string json =
            """{"feature":"SHIP-1","title":"t","kind":"waitingForMerge","hours":6.5,"label":"6.5 h","share_of_build":0.26,"waits":[{"from":"2026-10-20T09:00:00+00:00","to":"2026-10-20T15:30:00+00:00","hours":6.5,"label":"6.5 h","pull_request":"https://example.com/pull/1","items":["SHIP-2"]}]}""";

        RoundTrip<RetroExportDelay>(json).ShouldBe(json);
    }

    [Test]
    public void RetroExportCause_WhenRoundTripped_ShouldKeepTheContractNames()
    {
        const string json = """{"cause_ref":"slow-merge","cause":"c","feature":"SHIP-1","action":"SHIP-2"}""";

        RoundTrip<RetroExportCause>(json).ShouldBe(json);
    }

    [TestCase(FeatureDelayKind.WaitingForMerge, "\"waitingForMerge\"")]
    [TestCase(FeatureDelayKind.BetweenTasks, "\"betweenTasks\"")]
    [TestCase(FeatureDelayKind.Blocked, "\"blocked\"")]
    public void FeatureDelayKind_WhenSerialized_ShouldUseTheContractName(FeatureDelayKind kind, string expected)
    {
        JsonSerializer.Serialize(kind, Json).ShouldBe(expected);
    }
}
