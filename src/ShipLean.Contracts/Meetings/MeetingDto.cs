namespace ShipLean.Contracts.Meetings;

// One meeting. Transcript is null unless the caller asked for it (HasTranscript says whether there is one). Summary is Markdown.
// TranscriptEditedBy is the display name of whoever last overwrote the transcript, TranscriptEditedAtLabel when (the viewer's zone).
// StartedDayLabel ("Wed 21 Oct 2026") and TimeRangeLabel ("14:10–14:55") are the header's date. AddedByName is the person or agent that
// recorded it, AddedVia the MCP tool when an agent did (add_meeting, else null), AddedAtLabel when. Revision is the work item revision a
// PATCH sends back; StartedDate ("2026-10-21") and StartedTime ("14:10") are the start in the viewer's zone, the values a date and a time
// input hold and what UpdateMeetingRequest.StartedLocalDate and StartedLocalTime take back; openUrl is the page of the meeting. The
// transcript's size and opening ride on the single read without the text: TranscriptLineCount (non-blank lines), TranscriptWordCount and
// TranscriptPreview (about its first 100 characters), all null when there is no transcript. ExternalId is the meeting's ID in the tool
// it came from (Source), such as a recording ID; ExternalUrl opens the original there when the tool has a deep link (Plaud, or ScribeWorks when
// SHIPLEAN_SCRIBEWORKS_URL is set), else null.
public sealed record MeetingDto(
    string Key,
    string Title,
    DateTimeOffset StartedAt,
    string StartedAtLabel,
    string StartedDayLabel,
    string TimeRangeLabel,
    string StartedDate,
    string StartedTime,
    int? DurationMinutes,
    MeetingSource? Source,
    string? ExternalId,
    string? ExternalUrl,
    string? Summary,
    string? Transcript,
    bool HasTranscript,
    DateTimeOffset? TranscriptEditedAt,
    string? TranscriptEditedAtLabel,
    string? TranscriptEditedBy,
    string? AddedByName,
    string? AddedVia,
    string AddedAtLabel,
    IReadOnlyList<MeetingAttendeeDto> Attendees,
    int LinkCount,
    int AttachmentCount,
    int Revision,
    string OpenUrl,
    int? TranscriptLineCount,
    int? TranscriptWordCount,
    string? TranscriptPreview);
