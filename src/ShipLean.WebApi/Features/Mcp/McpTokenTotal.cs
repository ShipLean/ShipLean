using System.Text.Json.Serialization;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Core;

namespace ShipLean.WebApi.Features.Mcp;

// The total of a group of items as agents read it (SHIP-177 contract C3): everything, what is still open, and how much of the
// group has no estimate.
public sealed record McpTokenTotal(
    [property: JsonPropertyName("total")] long Total,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("left")] long Left,
    [property: JsonPropertyName("left_label")] string LeftLabel,
    [property: JsonPropertyName("unestimated")] int Unestimated)
{
    public static McpTokenTotal? From(TokenTotalDto? total) => total is null
        ? null
        : new McpTokenTotal(total.Total, TokenFormat.Format(total.Total), total.Left, TokenFormat.Format(total.Left), total.Unestimated);

    // "600k in total, 200k left, 2 unestimated", for summary lines.
    public string Describe(string of = "in total")
        => $"{Label} {of}, {LeftLabel} left" + (Unestimated > 0 ? $", {Unestimated} unestimated" : string.Empty);
}
