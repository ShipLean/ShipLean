using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Planning;

// A plan's feature (its key) and its waves in order. StartableWave is the first wave not done, null when every one is. Estimates compares what tasks really used with their sizes.
public sealed record PlanStatusResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("feature")] string Feature,
    [property: JsonPropertyName("waves")] IReadOnlyList<PlanStatusWave> Waves,
    [property: JsonPropertyName("startable_wave")] string? StartableWave,
    [property: JsonPropertyName("estimates")] PlanStatusEstimates Estimates) : McpResult(Project, OpenUrl);
