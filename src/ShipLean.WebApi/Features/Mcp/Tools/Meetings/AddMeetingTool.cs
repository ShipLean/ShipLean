using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.Globalization;
using System.Text.RegularExpressions;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Meetings;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Payloads;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;

namespace ShipLean.WebApi.Features.Mcp.Tools.Meetings;

[McpServerToolType]
internal sealed partial class AddMeetingTool(ProjectResolver projects, IMeetingsGate gate, IMeetingStore store, CaptureSupport support)
{
    [GeneratedRegex(@"(Z|[+-]\d{2}:?\d{2})$", RegexOptions.IgnoreCase)]
    private static partial Regex EndsWithOffset();

    [McpServerTool(Name = "add_meeting"), McpScope(McpScopes.Write), McpPayload]
    [Description("Record a meeting in a project that has Meetings turned on: title, start time and optionally the duration, source, external ID, summary (Markdown), transcript (stored exactly as given) and attendees. Each attendee name becomes a project member only when exactly one member matches it by display name, first name or email; otherwise it stays plain text. The result lists the matched and unmatched names. The meeting has no links: add them with link. An external ID that another meeting of the project already has is refused with a conflict naming that meeting, so an import can skip what it added before. A large transcript goes by create_payload_upload with field transcript (curl -T) and payload.")]
    public async Task<CallToolResult> AddMeeting(
        [Description("The meeting's title.")] string title,
        [Description("When it started, as an ISO 8601 time with an offset, such as 2026-10-19T09:10:00Z.")] string started_at,
        [Description("The project key, such as SHIP. Leave out when you are in one project.")] string? project = null,
        [Description("How long it ran, in minutes. More than zero.")] int? duration_minutes = null,
        [Description("The tool it came from: plaud, scribeworks, or other for any other tool.")] string? source = null,
        [Description("The meeting's ID in the tool it came from, such as a Plaud file ID (f_…) or a ScribeWorks recording id. At most one meeting in the project has it.")] string? external_id = null,
        [Description("The summary, as Markdown. " + MeetingSummaryGuidance.Text)] string? summary = null,
        [Description("The transcript with speaker names, as the transcription tool gave it.")] string? transcript = null,
        [Description("The attendees' names as transcribed, in order.")] IReadOnlyList<string>? attendees = null,
        [Description(McpPayloadTargets.ArgumentDescription)] string? payload = null,
        CancellationToken cancellationToken = default)
    {
        // Access and the Meetings gate come first, so a non-member gets not_found whatever they sent.
        var resolved = await projects.ResolveAsync(project, forWrite: true, cancellationToken);
        await gate.RequireEnabledAsync(resolved.Id, cancellationToken);
        if (!EndsWithOffset().IsMatch(started_at?.Trim() ?? string.Empty)
            || !DateTimeOffset.TryParse(started_at, CultureInfo.InvariantCulture, DateTimeStyles.None, out var startedAt))
        {
            throw ApiException.Validation("started_at must be an ISO 8601 time with an offset, such as 2026-10-19T09:10:00Z.", "started_at");
        }

        var result = await store.AddAsync(resolved.Id, new AddMeetingRequest(title, startedAt, duration_minutes, source, transcript, summary, attendees, external_id), cancellationToken);
        var matched = result.AttendeeMatches.Where(m => m.Matched).Select(m => $"{m.Name} (member: {m.MemberName})").ToList();
        var unmatched = result.AttendeeMatches.Where(m => !m.Matched).Select(m => m.Candidates > 1 ? $"{m.Name} ({m.Candidates} members match)" : m.Name).ToList();
        var url = (await support.BaseUrlAsync(cancellationToken)).TrimEnd('/') + result.Meeting.OpenUrl;
        var summaryText = $"Recorded {result.Meeting.Key}. Matched to members: {(matched.Count == 0 ? "none" : string.Join(", ", matched))}. Left as text: {(unmatched.Count == 0 ? "none" : string.Join(", ", unmatched))}.";
        return CaptureSupport.Reply(new AddMeetingResult(resolved.Key, url, result.Meeting.Key, result.Meeting.Title, matched, unmatched), summaryText);
    }
}
