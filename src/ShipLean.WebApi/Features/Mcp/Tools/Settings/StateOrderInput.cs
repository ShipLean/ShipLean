using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The order of one type's states.
public sealed record StateOrderInput
{
    [JsonPropertyName("type"), Description("The work item type: feature, story, bug, action, task or epic.")]
    public string? Type { get; init; }

    [JsonPropertyName("names"), Description("Every state of the type that remains after this change, by name, first to last. Use the new name of a renamed state.")]
    public IReadOnlyList<string>? Names { get; init; }
}
