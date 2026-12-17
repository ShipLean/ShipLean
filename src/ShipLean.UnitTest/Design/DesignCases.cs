using System.Text.Json;
using System.Text.Json.Nodes;
using ShipLean.TestSupport;

namespace ShipLean.UnitTest.Design;

// Reads the case files the TypeScript mirrors also read (src/ShipLean.TestSupport/DtoFixtures/design).
internal static class DesignCases
{
    public static JsonArray Read(string file)
        => JsonNode.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "design", file)))!.AsArray();
}
