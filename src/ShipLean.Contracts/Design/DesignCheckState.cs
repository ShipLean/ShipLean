using System.Text.Json.Serialization;

namespace ShipLean.Contracts.Design;

// The result of one design system check. The wire names are fixed per member, so they hold whatever serializer options a caller uses.
[JsonConverter(typeof(JsonStringEnumConverter<DesignCheckState>))]
public enum DesignCheckState
{
    [JsonStringEnumMemberName("pass")]
    Pass,
    [JsonStringEnumMemberName("fail")]
    Fail,
    [JsonStringEnumMemberName("claimed")]
    Claimed,
    [JsonStringEnumMemberName("notReported")]
    NotReported,
}
