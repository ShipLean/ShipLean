using System.Text.Json;
using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.DesignReview;

// What design_review returns: the review page's read (DesignReviewDto) without its Agent tab, each part in the page's own wire shape (camelCase, enums as camelCase strings).
// Anchor names, quotes and snippets are the page's own text.
public sealed record DesignReviewResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("feature")] JsonElement Feature,
    [property: JsonPropertyName("design")] JsonElement Design,
    [property: JsonPropertyName("asks")] JsonElement Asks,
    [property: JsonPropertyName("answers")] JsonElement Answers,
    [property: JsonPropertyName("comments")] JsonElement Comments) : McpResult(Project, OpenUrl);
