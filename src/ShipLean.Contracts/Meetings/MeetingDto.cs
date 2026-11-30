namespace ShipLean.Contracts.Meetings;

// One meeting. Transcript is null unless the caller asked for it (HasTranscript says whether there is one). Summary is Markdown.
// TranscriptEditedBy is the display name of whoever last overwrote the transcript. Revision is the work item revision a
// PATCH sends back; openUrl is the page of the meeting. The transcript's size and opening ride on the single read without
// the text: TranscriptLineCount (non-blank lines), TranscriptWordCount and TranscriptPreview (about its first 100
// characters), all null when there is no transcript.
public sealed record MeetingDto(
    string Key,
    string Title,
    DateTimeOffset StartedAt,
    string StartedAtLabel,
    int? DurationMinutes,
    string? Source,
    string? Summary,
    string? Transcript,
    bool HasTranscript,
    DateTimeOffset? TranscriptEditedAt,
    string? TranscriptEditedBy,
    IReadOnlyList<MeetingAttendeeDto> Attendees,
    int LinkCount,
    int AttachmentCount,
    int Revision,
    string OpenUrl,
    int? TranscriptLineCount,
    int? TranscriptWordCount,
    string? TranscriptPreview);
