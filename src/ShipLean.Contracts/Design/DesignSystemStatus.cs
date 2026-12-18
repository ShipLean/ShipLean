using System.Text.Json.Serialization;

namespace ShipLean.Contracts.Design;

// Where a project's design system stands. The wire names are fixed per member, so they hold whatever serializer options a caller uses.
[JsonConverter(typeof(JsonStringEnumConverter<DesignSystemStatus>))]
public enum DesignSystemStatus
{
    [JsonStringEnumMemberName("noRepository")]
    NoRepository,
    [JsonStringEnumMemberName("notRead")]
    NotRead,
    [JsonStringEnumMemberName("unreadable")]
    Unreadable,
    [JsonStringEnumMemberName("noManifest")]
    NoManifest,
    [JsonStringEnumMemberName("broken")]
    Broken,
    [JsonStringEnumMemberName("ok")]
    Ok,
    [JsonStringEnumMemberName("stale")]
    Stale,
}
