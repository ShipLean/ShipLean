using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// A workflow state to rename or recategorise. Its items stay in it.
public sealed record StateUpdateInput
{
    [JsonPropertyName("type"), Description("The work item type: feature, story, bug, action, task or epic.")]
    public string? Type { get; init; }

    [JsonPropertyName("name"), Description("The state's name now.")]
    public string? Name { get; init; }

    [JsonPropertyName("new_name"), Description("Its new name. Leave out to keep it.")]
    public string? NewName { get; init; }

    [JsonPropertyName("category"), Description("Its new category: proposed, in_progress, resolved, completed or removed. Leave out to keep it.")]
    public string? Category { get; init; }
}
