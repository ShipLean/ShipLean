using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Meetings;

namespace ShipLean.WebApi.Features.Mcp.Tools.Meetings;

public sealed record GetMeetingResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("started_at")] DateTimeOffset StartedAt,
    [property: JsonPropertyName("started_at_label")] string StartedAtLabel,
    [property: JsonPropertyName("duration_minutes")] int? DurationMinutes,
    [property: JsonPropertyName("source")] MeetingSource? Source,
    [property: JsonPropertyName("external_id")] string? ExternalId,
    [property: JsonPropertyName("external_url")] string? ExternalUrl,
    [property: JsonPropertyName("summary")] string? Summary,
    [property: JsonPropertyName("transcript")] string? Transcript,
    [property: JsonPropertyName("has_transcript")] bool HasTranscript,
    [property: JsonPropertyName("transcript_edited_at")] DateTimeOffset? TranscriptEditedAt,
    [property: JsonPropertyName("transcript_edited_by")] string? TranscriptEditedBy,
    [property: JsonPropertyName("attendees")] IReadOnlyList<MeetingAttendeeResult> Attendees,
    [property: JsonPropertyName("link_count")] int LinkCount,
    [property: JsonPropertyName("attachment_count")] int AttachmentCount,
    [property: JsonPropertyName("revision")] int Revision) : McpResult(Project, OpenUrl)
{
    public static GetMeetingResult From(MeetingDto m, string project, string openUrl)
        => new(
            project, openUrl, m.Key, m.Title, m.StartedAt, m.StartedAtLabel, m.DurationMinutes, m.Source, m.ExternalId, m.ExternalUrl, m.Summary, m.Transcript, m.HasTranscript,
            m.TranscriptEditedAt, m.TranscriptEditedBy, [.. m.Attendees.Select(MeetingAttendeeResult.From)], m.LinkCount, m.AttachmentCount, m.Revision);
}
