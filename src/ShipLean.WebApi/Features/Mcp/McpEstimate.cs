using System.Text.Json.Serialization;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Core;

namespace ShipLean.WebApi.Features.Mcp;

// An item's estimate as agents read it (SHIP-177 contract C8): its own, else the sum under it (marked Σ), else "?".
public sealed record McpEstimate(
    [property: JsonPropertyName("tokens")] long? Tokens,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("own")] bool Own,
    [property: JsonPropertyName("unestimated")] int Unestimated)
{
    public static McpEstimate? From(TokenEstimateDto? estimate) => estimate switch
    {
        null => null,
        { Own: { } own } => new McpEstimate(own, TokenFormat.Format(own), true, estimate.Unestimated),
        { ChildSum: { } sum } => new McpEstimate(sum, $"Σ{TokenFormat.Format(sum)}", false, estimate.Unestimated),
        _ => new McpEstimate(null, "?", false, estimate.Unestimated),
    };
}
