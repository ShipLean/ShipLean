using System.Text.Json.Nodes;

namespace ShipLean.TestSupport.Rituals;

// Reads the pinned wire shapes in DtoFixtures/rituals.
public static class RitualFixtures
{
    public static string Directory => Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "rituals");

    public static JsonNode Read(string file) => JsonNode.Parse(File.ReadAllText(Path.Combine(Directory, file)))!;

    // The wire shape files, not the two agent payloads.
    public static IReadOnlyList<string> WireFiles()
        => [.. System.IO.Directory.GetFiles(Directory, "ritual*.json").Select(Path.GetFileName).Order(StringComparer.Ordinal).Select(f => f!)];
}
