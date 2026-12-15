using System.Text.Json.Serialization;

namespace ShipLean.Contracts.Meetings;

// The tool a meeting came from (SHIP-2421). A provider with a deep link (MeetingSources.ExternalUrl) links the meeting's external ID to the
// original; Other is any tool ShipLean doesn't know. A new provider is a new member here, in the ck_meeting_source constraint and in the client.
[JsonConverter(typeof(JsonStringEnumConverter<MeetingSource>))]
public enum MeetingSource
{
    [JsonStringEnumMemberName("plaud")]
    Plaud,
    [JsonStringEnumMemberName("scribeworks")]
    ScribeWorks,
    [JsonStringEnumMemberName("other")]
    Other,
}
