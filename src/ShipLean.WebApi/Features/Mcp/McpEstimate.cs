using System.Text.Json.Serialization;
using ShipLean.Application.WorkItems.Estimates;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.WebApi.Features.Mcp;

// An item's estimate as agents read it (SHIP-177 contract C8): its own, else the sum under it (marked Σ), else "?".
public sealed record McpEstimate(
    [property: JsonPropertyName("tokens")] long? Tokens,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("own")] bool Own,
    [property: JsonPropertyName("unestimated")] int Unestimated)
{
    public static McpEstimate? From(TokenEstimateDto? estimate) => estimate is null
        ? null
        : new McpEstimate(estimate.Own ?? estimate.ChildSum, TokenLabel.Of(estimate) ?? "?", estimate.Own is not null, estimate.Unestimated);
}
