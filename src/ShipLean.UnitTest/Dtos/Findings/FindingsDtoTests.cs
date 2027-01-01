using System.Text.Json;
using System.Text.Json.Nodes;
using ShipLean.Contracts.Findings;
using ShipLean.UnitTest.Dtos.Boards;

namespace ShipLean.UnitTest.Dtos.Findings;

// The wire shapes of Findings: what the libraries send (K1) and what the page reads (K6).
[TestFixture]
public class FindingsDtoTests
{
    [TestCase("batch-js.json")]
    [TestCase("batch-mcp.json")]
    public void FindingsDtos_WhenRoundTripped_ShouldMatchTheSamples(string file)
    {
        var sample = BoardDtoFixture.Read("findings", file);

        var batch = sample.Deserialize<FindingsBatchDto>(JsonSerializerOptions.Web);
        var written = JsonSerializer.SerializeToNode(batch, JsonSerializerOptions.Web)!;
        DropAddedNulls(written, sample);

        JsonNode.DeepEquals(sample, written).ShouldBeTrue(written.ToJsonString());
    }

    [Test]
    public void FindingsDtos_WhenRoundTripped_ShouldMatchTheSamples()
    {
        BoardDtoFixture.SurvivesRoundTrip<FindingsViewDto>(BoardDtoFixture.Read("findings", "view.json")).ShouldBeTrue();
    }

    // A missing field and a null one mean the same to the collector (K1), so a null the DTO writes for a field the sample
    // leaves out is dropped. A null the sample spells out stays and has to come back.
    private static void DropAddedNulls(JsonNode written, JsonNode? sample)
    {
        if (written is JsonArray array)
        {
            for (var i = 0; i < array.Count; i++)
            {
                DropAddedNulls(array[i]!, sample?[i]);
            }
        }
        if (written is not JsonObject properties)
        {
            return;
        }
        var expected = sample as JsonObject;
        foreach (var (name, value) in properties.ToList())
        {
            if (value is not null)
            {
                DropAddedNulls(value, expected?[name]);
            }
            else if (expected?.ContainsKey(name) != true)
            {
                properties.Remove(name);
            }
        }
    }
}
