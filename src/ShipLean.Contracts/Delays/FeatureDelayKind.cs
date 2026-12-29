using System.Text.Json.Serialization;

namespace ShipLean.Contracts.Delays;

[JsonConverter(typeof(JsonStringEnumConverter<FeatureDelayKind>))]
public enum FeatureDelayKind
{
    [JsonStringEnumMemberName("waitingForMerge")]
    WaitingForMerge,
    [JsonStringEnumMemberName("betweenTasks")]
    BetweenTasks,
    [JsonStringEnumMemberName("blocked")]
    Blocked,
}
