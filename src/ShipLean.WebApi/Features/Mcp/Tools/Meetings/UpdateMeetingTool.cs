using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Meetings;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Payloads;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;

namespace ShipLean.WebApi.Features.Mcp.Tools.Meetings;

// Edits a meeting. A transcript or summary change overwrites the stored text for good; the history records only that it was edited.
[McpServerToolType]
internal sealed class UpdateMeetingTool(ItemResolver items, IMeetingsGate gate, IMeetingStore store, CaptureSupport support)
{
    private const string TranscriptReplaced = "Transcript replaced. The old text is gone for good.";
    private const string SummaryReplaced = "Summary replaced. The old text is gone for good.";

    [McpServerTool(Name = "update_meeting"), McpScope(McpScopes.Write), McpPayload]
    [Description("Edit a meeting: its title, start time, duration, source, external ID, summary, transcript and attendees. A transcript or summary change is a hard overwrite that can't be undone: the old text is not kept anywhere, and the history only says it was edited. An empty transcript or summary clears it. Fields you leave out stay as they are. An attendee change sets the attendee at a position to a project member (member_id) or back to plain text (member_id null); the name as transcribed never changes. Large text goes through create_payload_upload and `payload`.")]
    public async Task<CallToolResult> UpdateMeeting(
        [Description("The meeting's key, such as SHIP-2400.")] string key,
        [Description("The new title.")] string? title = null,
        [Description("The new start time, an ISO 8601 time.")] string? started_at = null,
        [Description("The new duration in minutes.")] int? duration_minutes = null,
        [Description("The new source: plaud, scribeworks, or other for any other tool. Empty clears it.")] string? source = null,
        [Description("The new external ID (the meeting's ID in the tool it came from); an empty string removes it. Refused when another meeting of the project has it.")] string? external_id = null,
        [Description("The new summary, in Markdown. Replaces the old one for good. " + MeetingSummaryGuidance.Text)] string? summary = null,
        [Description("The new transcript. Replaces the old one for good; send an empty string to remove it.")] string? transcript = null,
        [Description("Attendee changes: each has a position and a member_id (a project member's id, or null for plain text).")] IReadOnlyList<MeetingAttendeeInput>? attendees = null,
        [Description("The revision you read. Leave out to change the meeting as it is now; give it to be refused when someone changed it since.")] int? revision = null,
        [Description(McpPayloadTargets.ArgumentDescription)] string? payload = null,
        CancellationToken cancellationToken = default)
    {
        var item = await items.ResolveAsync(key, ProjectRole.Member, null, "key", cancellationToken);
        // The read answers not_found for a key that is not a meeting before the gate is asked.
        var before = await store.GetAsync(item.Key, false, cancellationToken);
        await gate.RequireEnabledAsync(item.ProjectId, cancellationToken);
        var request = new UpdateMeetingRequest(
            revision ?? before.Revision, title, MeetingToolArgs.Time(started_at, "started_at"), duration_minutes, source, summary, transcript, attendees?.Select(a => a.ToChange()).ToList(), ExternalId: external_id);
        var after = await store.UpdateAsync(item.Key, request, cancellationToken);
        var transcriptReplaced = after.TranscriptEditedAt != before.TranscriptEditedAt;
        var summaryReplaced = after.Summary != before.Summary;
        var message = string.Join(" ", new[] { transcriptReplaced ? TranscriptReplaced : null, summaryReplaced ? SummaryReplaced : null }.OfType<string>().DefaultIfEmpty($"Updated {after.Key}."));
        var projectKey = after.OpenUrl.Split('/', StringSplitOptions.RemoveEmptyEntries)[1];
        var result = new UpdateMeetingResult(
            projectKey, $"{(await support.BaseUrlAsync(cancellationToken)).TrimEnd('/')}{after.OpenUrl}", after.Key, after.Revision, transcriptReplaced, summaryReplaced, message);
        return CaptureSupport.Reply(result, message);
    }
}
