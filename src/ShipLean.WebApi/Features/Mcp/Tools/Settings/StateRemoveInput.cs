using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// A workflow state to remove.
public sealed record StateRemoveInput
{
    [JsonPropertyName("type"), Description("The work item type: feature, story, bug, action, task or epic.")]
    public string? Type { get; init; }

    [JsonPropertyName("name"), Description("The state's name.")]
    public string? Name { get; init; }

    [JsonPropertyName("move_items_to"), Description("The state of the same type its items move to. It may be one added in this call.")]
    public string? MoveItemsTo { get; init; }
}
