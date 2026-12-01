using System.Text.Json.Serialization;
using ShipLean.Contracts.Meetings;

namespace ShipLean.WebApi.Features.Mcp.Tools.Meetings;

// One meeting in a list_meetings result: never the transcript or the summary.
public sealed record MeetingListEntry(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("started_at")] DateTimeOffset StartedAt,
    [property: JsonPropertyName("external_id")] string? ExternalId,
    [property: JsonPropertyName("attendees")] IReadOnlyList<string> Attendees,
    [property: JsonPropertyName("link_count")] int LinkCount,
    [property: JsonPropertyName("attachment_count")] int AttachmentCount)
{
    public static MeetingListEntry From(MeetingListItemDto item)
        => new(item.Key, item.Title, item.StartedAt, item.ExternalId, [.. item.Attendees.Select(a => a.MemberName ?? a.Name)], item.LinkCount, item.AttachmentCount);
}
