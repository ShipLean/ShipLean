using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Application.Features.Meetings;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;

namespace ShipLean.WebApi.Features.Mcp.Tools.Meetings;

[McpServerToolType]
internal sealed class GetMeetingTool(MeetingEndpoints meetings, CaptureSupport support)
{
    [McpServerTool(Name = "get_meeting"), McpScope(McpScopes.Read)]
    [Description("Read one meeting by its key: title, start time, duration, source, summary, attendees (each a member or plain text), and how many links and attachments it has. The transcript is left out unless include_transcript is true, since it can be long.")]
    public async Task<CallToolResult> GetMeeting(
        [Description("The meeting's key, such as SHIP-2400.")] string key,
        [Description("Include the full transcript. Default false.")] bool include_transcript = false,
        CancellationToken cancellationToken = default)
    {
        var meeting = await meetings.GetAsync((key ?? string.Empty).Trim().ToUpperInvariant(), include_transcript, cancellationToken);
        var url = (await support.BaseUrlAsync(cancellationToken)).TrimEnd('/') + meeting.OpenUrl;
        return CaptureSupport.Reply(GetMeetingResult.From(meeting, meeting.OpenUrl.Split('/')[2], url), $"{meeting.Key}: {meeting.Title} ({meeting.StartedAtLabel}).");
    }
}
