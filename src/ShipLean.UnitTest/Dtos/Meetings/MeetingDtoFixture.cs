using System.Text.Json;
using System.Text.Json.Nodes;
using ShipLean.TestSupport;

namespace ShipLean.UnitTest.Dtos.Meetings;

// Reads a fixture from DtoFixtures/meetings and checks a shape survives the round trip through the API's JSON options. Absent
// and null differ: every field is on the wire.
internal static class MeetingDtoFixture
{
    public static readonly JsonSerializerOptions Options = ApiJson.CreateOptions();

    public static JsonNode Read(string name, params string[] path)
    {
        var node = JsonNode.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "meetings", name)))!;
        return path.Aggregate(node, (current, step) => current[step]!);
    }

    public static T Deserialize<T>(string name, params string[] path) => Read(name, path).Deserialize<T>(Options)!;

    public static bool SurvivesRoundTrip<T>(JsonNode node)
        => JsonNode.DeepEquals(node, JsonSerializer.SerializeToNode(node.Deserialize<T>(Options), Options));
}
