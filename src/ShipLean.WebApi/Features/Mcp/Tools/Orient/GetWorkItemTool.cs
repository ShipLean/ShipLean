using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Application.Features.Mcp.Agents;
using ShipLean.Application.Features.Mcp.Orient;
using ShipLean.Application.WorkItems.History;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Asks;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Comments;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Meetings;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.TaskChanges;
using ShipLean.Contracts.WorkItems;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Contracts.WorkItems.Reads.Tree;
using ShipLean.Core;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Feature;
using ShipLean.WebApi.Features.Mcp.Usage;

namespace ShipLean.WebApi.Features.Mcp.Tools.Orient;

[McpServerToolType]
internal sealed class GetWorkItemTool(
    ItemResolver items,
    IWorkItemStore store,
    ICommentStore comments,
    IAttachmentStore attachments,
    IWorkTreeReads tree,
    OrientReads reads,
    IAgentAddresses addresses,
    IItemAsks asks,
    AgentSessionMcpReads agentSessions,
    IRunLogAttachments runLogs,
    ITaskCommits taskCommits,
    ICodeComments codeComments,
    TimeProvider clock,
    IViewerZone viewerZone,
    McpItemTypeSlot itemType,
    IMeetingLinks meetingLinks,
    IMeetingsGate meetingsGate,
    IStateLockReads stateLocks,
    ITokenEstimates estimates)
{
    private const int CommentCount = 5;
    private const int HistoryCount = 10;
    private const int AgentSessionCount = 5;
    private const int ChangeTextLength = 200;

    [McpServerTool(Name = "get_work_item"), McpScope(McpScopes.Read)]
    [Description("Everything about one work item by key, like SHIP-123: its fields, revision, the parents above it, its children with their states, links, its attachments, the last 5 comments (or the 5 before comments_before) and the last 10 history entries (with the agent's name when an agent made the change) and its 5 newest agent sessions (agent_sessions: state and why each ended; get_agent_session reads one). state_lock names the agent holding the state now, or is null. A Feature also has its measure (what, today, target, by, source and, once someone has looked, result); it is left out when none is set. Keep the revision if you mean to change the item.")]
    public async Task<CallToolResult> GetWorkItemAsync(
        [Description("The work item key, like SHIP-123.")] string key,
        [Description("ISO 8601 time of the oldest comment you already have; returns the 5 comments before it.")] string? comments_before = null,
        CancellationToken cancellationToken = default)
    {
        var item = await items.ResolveAsync(key, ProjectRole.Member, field: "key", cancellationToken: cancellationToken);
        var snapshot = await store.GetAsync(item.Id, cancellationToken);
        var revisions = (await store.GetRevisionsAsync(item.Id, cancellationToken)).OrderByDescending(r => r.Rev).Take(HistoryCount).ToList();
        var (page, commentsOlder) = CommentPage(await comments.ListAsync(item.Id, cancellationToken), comments_before);
        // D10: an agent session's run log is listed to project admins only.
        var hiddenRunLogs = await runLogs.HiddenAsync(item.Id, item.Role, cancellationToken);
        var listed = (await attachments.ListAsync(item.Id, cancellationToken)).Where(a => !hiddenRunLogs.Contains(a.Id)).ToList();
        var children = (await tree.DescendantsAsync(item.ProjectId, item.Id, null, cancellationToken)).Where(c => c.Depth == 1).ToList();
        var tokens = await estimates.ForAsync(item.ProjectId, [item.Id, .. children.Select(c => c.Id)], cancellationToken);
        var isFeature = snapshot.Type == WorkItemTypeId.Feature;
        itemType.Value = snapshot.Type.ToString().ToLowerInvariant();
        var names = await reads.NamesAsync(
            item.Id,
            [.. revisions.Where(r => r.ChangedBy is not null).Select(r => r.ChangedBy!.Value).Concat(isFeature && snapshot.StatusVerifiedBy is { } verifier ? [verifier] : []).Distinct()],
            cancellationToken);
        var itemAsks = await asks.GetAsync(item.Id, cancellationToken);
        var sessions = await agentSessions.NewestAsync(item.Id, AgentSessionCount, cancellationToken);
        var automations = await stateLocks.ForSessionsAsync([.. sessions.Select(s => s.Id)], cancellationToken);
        var locks = await stateLocks.ForItemsAsync([item.Id], cancellationToken);
        var (commits, openComments) = await ItemCodeReads.ReadAsync(taskCommits, codeComments, snapshot.Type, item.Id, cancellationToken);
        var issuer = (await addresses.ForCurrentRequestAsync(cancellationToken)).Issuer;
        var meetings = await MeetingsAsync(snapshot.Type, item, cancellationToken);

        var result = new WorkItemResult(
            names.ProjectKey,
            McpOpenUrls.WorkItem(issuer, names.ProjectKey, snapshot.Key),
            snapshot.Key,
            snapshot.Type.ToString(),
            snapshot.Title,
            names.StateName,
            names.AssigneeName,
            names.SprintName,
            snapshot.Priority,
            tokens is null ? snapshot.Points : null,
            snapshot.Severity,
            snapshot.Tags,
            snapshot.Description,
            [.. snapshot.AcceptanceCriteria.Select(c => new WorkItemResult.Criterion(c.Text, c.Done))],
            snapshot.ReproSteps,
            snapshot.Revision,
            [.. names.Parents.Select(p => new WorkItemResult.Ref(p.Key, p.Type, p.Title))],
            [.. children.Select(c => new WorkItemResult.Child(c.Key, c.Type.Name, c.Title, c.State.Name, c.Assignee?.Name, McpEstimate.From(tokens?[c.Id])))],
            [.. snapshot.Links.Select(l => new WorkItemResult.Link(CamelCase(l.Value.Type), l.Value.Key, l.Value.Title, l.Value.Url))],
            [.. page.Select(c => new WorkItemResult.Comment(c.Author?.Name, c.AgentName, c.CreatedAt.ToString("O"), DisplayDate.Relative(c.CreatedAt, clock.GetUtcNow(), viewerZone.Zone), c.Body))],
            commentsOlder,
            [.. listed.Select(a => new WorkItemResult.Attachment(
                a.Name, a.SizeBytes, a.ContentType, a.Kind == AttachmentKind.Markdown, a.UploadedBy?.Name, a.CreatedAt.ToString("O"), a.AgentName, a.Via,
                a.YouTube is { } y ? new WorkItemResult.AttachmentYouTube(y.State.ToString().ToLowerInvariant(), y.Url, y.Privacy?.ToString().ToLowerInvariant(), y.Failure, y.Warning, y.DeletedLabel) : null, a.ScreenMockup))],
            [.. revisions.Select(r => new WorkItemResult.HistoryEntry(
                r.Rev,
                r.ChangedBy is { } who && names.Users.TryGetValue(who, out var name) ? name : null,
                r.AgentName,
                r.ChangedAt.ToString("O"),
                [.. r.Changes.Select(EstimateHistoryLabels.Labelled).Select(c => new WorkItemResult.Change(c.Field, Shown(c.FromLabel, c.From), Shown(c.ToLabel, c.To)))]))],
            [.. itemAsks.Decisions.Select(d => new WorkItemResult.DecisionView(
                d.Number, d.Label, d.Question, d.Recommended, d.Alternatives, d.CurrentAnswer, d.AnswerKind.ToString().ToLowerInvariant(), d.State.ToString().ToLowerInvariant(),
                d.RaisedBy.Name, d.RaisedAgentName, d.RaisedAt.ToString("O"), d.AnsweredBy?.Name, d.AnsweredAgentName, d.AnsweredAt?.ToString("O"), d.History.Count))],
            [.. itemAsks.Questions.Select(q => new WorkItemResult.QuestionView(
                q.Number, q.Label, q.Text, q.Options, q.State.ToString().ToLowerInvariant(), q.AskedBy.Name, q.AgentName, q.AskedAt.ToString("O"),
                q.Answer is { } a ? new WorkItemResult.QuestionAnswer(a.Body, a.By?.Name, a.AgentName, a.At.ToString("O")) : null,
                q.WithdrawnAt?.ToString("O")))],
            itemAsks.OpenQuestions,
            itemAsks.OpenDecisions,
            [.. sessions.Select(s => AgentSessionLineOf(s, item.Role, automations.GetValueOrDefault(s.Id)))],
            commits,
            openComments,
            isFeature ? snapshot.Goal : null,
            isFeature ? snapshot.StatusLine : null,
            isFeature ? VerifiedLine.Of(snapshot, VerifierName(snapshot, names), clock, viewerZone) : null,
            isFeature ? snapshot.Slug : null,
            StartedLabel(snapshot),
            snapshot.Type == WorkItemTypeId.Bug ? snapshot.FoundBeforeRelease : null,
            meetings,
            await ItemCodeReads.QueuedAsync(taskCommits, snapshot.Type, item.Id, cancellationToken),
            StateLockOf(locks.GetValueOrDefault(item.Id)),
            McpEstimate.From(tokens?[item.Id]),
            snapshot.SharedBranch,
            WorkItemResult.MeasureView.From(snapshot.Measure));
        return OrientReply.Of(result, $"{result.Key} {result.Title}: {result.State}, revision {result.Revision}, {result.Children.Count} children, {result.Attachments.Count} attachments, {result.Comments.Count} recent comments{AsksSuffix(itemAsks)}.");
    }

    // Null for a meeting (get_meeting reads it) and when the project has Meetings off, so the field is left out.
    private async Task<IReadOnlyList<MeetingLine>?> MeetingsAsync(WorkItemTypeId type, ResolvedItem item, CancellationToken cancellationToken)
    {
        if (type == WorkItemTypeId.Meeting || !await meetingsGate.IsEnabledAsync(item.ProjectId, cancellationToken))
        {
            return null;
        }
        return [.. (await meetingLinks.LinkedToAsync(item.Id, cancellationToken)).Select(meeting => MeetingLine.From(meeting))];
    }

    // " · 2 open questions · 4 decisions going with recommended": only the parts that are not zero.
    private static string AsksSuffix(ItemAsksDto asks)
    {
        var going = asks.OpenDecisions;
        var text = string.Empty;
        if (asks.OpenQuestions > 0)
        {
            text += $" · {asks.OpenQuestions} open {Plural(asks.OpenQuestions, "question")}";
        }
        if (going > 0)
        {
            text += $" · {going} {Plural(going, "decision")} going with recommended";
        }
        return text;
    }

    private static WorkItemResult.StateLockView? StateLockOf(StateLockDto? held)
        => held is null ? null : new(held.AgentName, held.Phase, held.Since.ToUniversalTime().ToString("O"), held.SessionId);

    private static WorkItemResult.AgentSessionLine AgentSessionLineOf(AgentSessionRow session, ProjectRole role, AutomationSessionView? automation)
    {
        var end = AgentSessionVisibility.Apply(session.EndReason, session.EndDetail, null, role);
        return new WorkItemResult.AgentSessionLine(
            session.Id, session.Connection, session.State, session.Started.ToString("O"),
            session.State == "stale" ? null : session.Ended?.ToString("O"),
            end.EndReason, end.EndText,
            automation?.StateLocked == true, WorkItemResult.AutomationResultLine.From(automation?.Result));
    }

    private static string Plural(int count, string noun) => count == 1 ? noun : noun + "s";

    private static (IReadOnlyList<CommentDto> Page, string? Older) CommentPage(IReadOnlyList<CommentDto> all, string? before)
    {
        var ordered = all.OrderByDescending(c => c.CreatedAt).ToList();
        if (!string.IsNullOrWhiteSpace(before))
        {
            if (!DateTimeOffset.TryParse(before, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var cursor))
            {
                throw ApiException.Validation("comments_before must be an ISO 8601 time, such as 2026-10-20T09:00:00Z.", "comments_before");
            }
            ordered = ordered.Where(c => c.CreatedAt < cursor).ToList();
        }
        var page = ordered.Take(CommentCount).ToList();
        if (page.Count == 0)
        {
            return (page, null);
        }
        var oldest = page[^1].CreatedAt;
        var older = ordered.Count > CommentCount ? oldest.ToString("O") : null;
        return (page, older);
    }

    private static string? VerifierName(WorkItemSnapshot snapshot, ItemNames names)
        => snapshot.StatusVerifiedBy is { } by && names.Users.TryGetValue(by, out var name) ? name : null;

    private string? StartedLabel(WorkItemSnapshot snapshot)
        => snapshot is { Type: WorkItemTypeId.Feature, StartedOn: { } started }
            ? DisplayDate.ShortDay(DisplayDate.StartOfDay(started, viewerZone.Zone), clock.GetUtcNow(), viewerZone.Zone)
            : null;

    private static string CamelCase(LinkType type) => char.ToLowerInvariant(type.ToString()[0]) + type.ToString()[1..];

    private static string? Text(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.String => value.GetString(),
        _ => value.ToString(),
    };

    // The label the person saw, else the stored value as text; long text is cut so a rewritten description stays readable.
    private static string? Shown(string? label, JsonElement value)
    {
        var text = label ?? Text(value);
        return text is { Length: > ChangeTextLength } ? text[..ChangeTextLength] + "…" : text;
    }
}
