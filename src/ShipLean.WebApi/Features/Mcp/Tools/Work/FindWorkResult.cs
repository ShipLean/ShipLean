using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Work;

internal sealed record FindWorkResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("sprint")] string? Sprint,
    [property: JsonPropertyName("items")] IReadOnlyList<ReadyItem> Items,
    [property: JsonPropertyName("more"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? More = null) : McpResult(Project, OpenUrl);
