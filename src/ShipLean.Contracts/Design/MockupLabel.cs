using System.Text.Json.Serialization;

namespace ShipLean.Contracts.Design;

// How a Feature's mock-ups are labelled on Design › Mock-ups, from the Feature's state category (MockupLabels.Of).
// The camelCase wire names are fixed per member, so they hold whatever serializer options a caller uses.
[JsonConverter(typeof(JsonStringEnumConverter<MockupLabel>))]
public enum MockupLabel
{
    [JsonStringEnumMemberName("proposed")]
    Proposed,
    [JsonStringEnumMemberName("inProgress")]
    InProgress,
    [JsonStringEnumMemberName("shipped")]
    Shipped,
    [JsonStringEnumMemberName("dropped")]
    Dropped,
}
