using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Meetings;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;

namespace ShipLean.WebApi.Features.Mcp.Tools.Meetings;

// The Meetings page's list and filters, newest first. It lists meetings only, never work items.
[McpServerToolType]
internal sealed class ListMeetingsTool(ProjectResolver projects, IProjectAccess access, IMeetingsGate gate, IMeetingStore store, CaptureSupport support)
{
    [McpServerTool(Name = "list_meetings"), McpScope(McpScopes.Read)]
    [Description("List a project's meetings, newest first: key, title, start time, external ID, attendees and how many links and attachments each has. Filter by start time, attendee, meetings with no links (the post-processing queue), words in the title or summary, and external ID (exact), which finds the meeting an import already added. It never returns a transcript or summary: use get_meeting for those.")]
    public async Task<CallToolResult> ListMeetings(
        [Description("The project key, such as SHIP. Needed when the user is in more than one project.")] string? project = null,
        [Description("Only meetings that started at or after this ISO 8601 time.")] string? from = null,
        [Description("Only meetings that started at or before this ISO 8601 time.")] string? to = null,
        [Description("Only meetings with this attendee: a name as transcribed, a member's name or a member id.")] string? attendee = null,
        [Description("True to list only meetings that have no links.")] bool? unlinked = null,
        [Description("Words that must each appear in the title or summary.")] string? words = null,
        [Description("Only the meeting with this external ID (its ID in the tool it came from), an exact match.")] string? external_id = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await projects.ResolveAsync(project, forWrite: false, cancellationToken);
        await access.RequireAsync(resolved.Id, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(resolved.Id, cancellationToken);
        var filter = new MeetingFilter(MeetingToolArgs.Time(from, "from"), MeetingToolArgs.Time(to, "to"), attendee, unlinked ?? false, words, external_id);
        var list = await store.ListAsync(resolved.Id, filter, cancellationToken);
        var url = await support.BaseUrlAsync(cancellationToken);
        var result = new ListMeetingsResult(resolved.Key, $"{url.TrimEnd('/')}/p/{resolved.Key}/meetings", list.Total, [.. list.Items.Select(MeetingListEntry.From)]);
        return CaptureSupport.Reply(result, $"{list.Total} meetings.");
    }
}
