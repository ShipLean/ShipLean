using System.Text.Json;
using System.Text.Json.Nodes;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.TestSupport;

namespace ShipLean.UnitTest.Dtos.Estimates;

[TestFixture]
public class TokenEstimateDtoTests
{
    private static readonly JsonSerializerOptions Options = ApiJson.CreateOptions();

    private static JsonNode Read()
        => JsonNode.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "estimates", "token-estimates.json")))!;

    private static bool SurvivesRoundTrip<T>(JsonNode node)
        => JsonNode.DeepEquals(node, JsonSerializer.SerializeToNode(node.Deserialize<T>(Options), Options));

    [TestCase("own")]
    [TestCase("ownOnATaskOverTheLimit")]
    [TestCase("ownAndSum")]
    [TestCase("sumOnly")]
    [TestCase("notEstimated")]
    public void TokenEstimateDto_WhenRoundTripped_ShouldMatchTheFixture(string state)
    {
        SurvivesRoundTrip<TokenEstimateDto>(Read()["estimates"]![state]!).ShouldBeTrue();
    }

    [Test]
    public void TokenTotalDto_WhenRoundTripped_ShouldMatchTheFixture()
    {
        SurvivesRoundTrip<TokenTotalDto>(Read()["total"]!).ShouldBeTrue();
    }
}
