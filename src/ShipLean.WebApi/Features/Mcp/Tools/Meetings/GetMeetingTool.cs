using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Meetings;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;

namespace ShipLean.WebApi.Features.Mcp.Tools.Meetings;

[McpServerToolType]
internal sealed class GetMeetingTool(ItemResolver items, IMeetingsGate gate, IMeetingStore store, CaptureSupport support)
{
    [McpServerTool(Name = "get_meeting"), McpScope(McpScopes.Read)]
    [Description("Read one meeting by its key: title, start time, duration, source (plaud, scribeworks or other), external ID and external_url (the original in its tool, for a Plaud meeting with an external ID, or a ScribeWorks one when this server knows the ScribeWorks address), summary, attendees (each a member or plain text), and how many links and attachments it has. The transcript is left out unless include_transcript is true, since it can be long.")]
    public async Task<CallToolResult> GetMeeting(
        [Description("The meeting's key, such as SHIP-2400.")] string key,
        [Description("Include the full transcript. Default false.")] bool include_transcript = false,
        CancellationToken cancellationToken = default)
    {
        var resolved = await items.ResolveAsync(key, ProjectRole.Member, field: "key", cancellationToken: cancellationToken);
        // The read answers not_found for a key that is not a meeting before the gate is asked.
        var meeting = await store.GetAsync(resolved.Key, include_transcript, cancellationToken);
        await gate.RequireEnabledAsync(resolved.ProjectId, cancellationToken);
        var url = (await support.BaseUrlAsync(cancellationToken)).TrimEnd('/') + meeting.OpenUrl;
        return CaptureSupport.Reply(GetMeetingResult.From(meeting, resolved.Key[..resolved.Key.LastIndexOf('-')], url), $"{meeting.Key}: {meeting.Title} ({meeting.StartedAtLabel}).");
    }
}
