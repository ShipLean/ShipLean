using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// Changes to the workflow states. Adds run first, then updates, order and removes.
public sealed record StateSettingsInput
{
    [JsonPropertyName("add"), Description("States to add.")]
    public IReadOnlyList<StateAddInput>? Add { get; init; }

    [JsonPropertyName("update"), Description("States to rename or put in another category.")]
    public IReadOnlyList<StateUpdateInput>? Update { get; init; }

    [JsonPropertyName("order"), Description("New orders, one per type.")]
    public IReadOnlyList<StateOrderInput>? Order { get; init; }

    [JsonPropertyName("remove"), Description("States to remove. Their items move to the state you name.")]
    public IReadOnlyList<StateRemoveInput>? Remove { get; init; }
}
