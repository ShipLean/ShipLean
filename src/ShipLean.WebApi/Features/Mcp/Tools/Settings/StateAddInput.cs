using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// A workflow state to add.
public sealed record StateAddInput
{
    [JsonPropertyName("type"), Description("The work item type: feature, story, bug, action, task or epic.")]
    public string? Type { get; init; }

    [JsonPropertyName("name"), Description("The new state's name.")]
    public string? Name { get; init; }

    [JsonPropertyName("category"), Description("Proposed, in_progress, resolved, completed or removed.")]
    public string? Category { get; init; }
}
