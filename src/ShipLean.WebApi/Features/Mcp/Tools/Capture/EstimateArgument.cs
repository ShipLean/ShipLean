using ShipLean.Contracts.Errors;
using ShipLean.Contracts.WorkItems;
using ShipLean.Core;

namespace ShipLean.WebApi.Features.Mcp.Tools.Capture;

// The `estimate` argument of the item tools (SHIP-177 contract C8): text such as "60k". Which unit a project takes is the
// store's to say, not this.
internal static class EstimateArgument
{
    public const string Description = "An estimate in tokens, such as 60k or 1.5m.";

    // Null for no text and for an empty one.
    public static long? Tokens(string? text, string field)
        => TokenFormat.TryParse(text, out var tokens) ? tokens : throw ApiException.Validation("An estimate is a number of tokens, such as 60k or 1.5m.", field);

    // Null when the argument was left out; an empty one clears the estimate.
    public static FieldSet<long?>? Change(string? text, string field) => text is null ? null : new FieldSet<long?>(Tokens(text, field));
}
