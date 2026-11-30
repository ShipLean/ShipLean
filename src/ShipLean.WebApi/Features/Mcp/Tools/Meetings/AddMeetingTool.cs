using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Application.Features.Meetings;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Meetings;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Payloads;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;

namespace ShipLean.WebApi.Features.Mcp.Tools.Meetings;

[McpServerToolType]
internal sealed class AddMeetingTool(ProjectResolver projects, MeetingEndpoints meetings, CaptureSupport support)
{
    [McpServerTool(Name = "add_meeting"), McpScope(McpScopes.Write), McpPayload]
    [Description("Record a meeting in a project that has Meetings turned on: title, start time and optionally the duration, source, summary (Markdown), transcript (stored exactly as given) and attendees. Each attendee name becomes a project member only when exactly one member matches it by display name, first name or email; otherwise it stays plain text. The result lists the matched and unmatched names. The meeting has no links: add them with link. A large transcript goes by create_payload_upload with field transcript (curl -T) and payload.")]
    public async Task<CallToolResult> AddMeeting(
        [Description("The meeting's title.")] string title,
        [Description("When it started, as an ISO 8601 time with an offset, such as 2026-10-19T09:10:00Z.")] string started_at,
        [Description("The project key, such as SHIP. Leave out when you are in one project.")] string? project = null,
        [Description("How long it ran, in minutes. More than zero.")] int? duration_minutes = null,
        [Description("Where it came from, such as the transcription tool's name.")] string? source = null,
        [Description("The summary, as Markdown.")] string? summary = null,
        [Description("The transcript with speaker names, as the transcription tool gave it.")] string? transcript = null,
        [Description("The attendees' names as transcribed, in order.")] IReadOnlyList<string>? attendees = null,
        [Description(McpPayloadTargets.ArgumentDescription)] string? payload = null,
        CancellationToken cancellationToken = default)
    {
        if (!DateTimeOffset.TryParse(started_at, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var startedAt))
        {
            throw ApiException.Validation("started_at must be an ISO 8601 time with an offset, such as 2026-10-19T09:10:00Z.", "started_at");
        }

        var resolved = await projects.ResolveAsync(project, forWrite: true, cancellationToken);
        var result = await meetings.AddAsync(resolved.Id, new AddMeetingRequest(title, startedAt, duration_minutes, source, transcript, summary, attendees), cancellationToken);
        var matched = result.AttendeeMatches.Where(m => m.Matched).Select(m => $"{m.Name} (member: {m.MemberName})").ToList();
        var unmatched = result.AttendeeMatches.Where(m => !m.Matched).Select(m => m.Candidates > 1 ? $"{m.Name} ({m.Candidates} members match)" : m.Name).ToList();
        var url = (await support.BaseUrlAsync(cancellationToken)).TrimEnd('/') + result.Meeting.OpenUrl;
        var summaryText = $"Recorded {result.Meeting.Key}. Matched to members: {(matched.Count == 0 ? "none" : string.Join(", ", matched))}. Left as text: {(unmatched.Count == 0 ? "none" : string.Join(", ", unmatched))}.";
        return CaptureSupport.Reply(new AddMeetingResult(resolved.Key, url, result.Meeting.Key, result.Meeting.Title, matched, unmatched), summaryText);
    }
}
