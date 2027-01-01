using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.WorkItems;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Payloads;
using ShipLean.WebApi.Features.Mcp.Notes;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Writes;

namespace ShipLean.WebApi.Features.Mcp.Tools.Capture;

[McpServerToolType]
internal sealed class RefineTools(ItemResolver itemResolver, IWorkItemStore store, NoteWriter notes, StaleWrites writes, CaptureSupport support, ITokenEstimates estimates)
{
    [McpServerTool(Name = "refine_work_item"), McpScope(McpScopes.Write), McpPayload]
    [Description("Improve one work item: rewrite its title, description or acceptance criteria, and set its points or estimate, tags, priority, severity, found_before_release (a bug only), shared_branch and measure (a Feature only) or parent. A rewritten checklist keeps the ticked state of every line whose text is unchanged. Pass expected_revision (from get_work_item) to refuse if someone has edited it since you read it. A note becomes a comment explaining the change. It does not change state: to move or close an item, use update_progress. When the new description is already in a file or is over about 20 KB, upload it with create_payload_upload (curl -T) and pass payload.")]
    public async Task<CallToolResult> RefineWorkItem(
        [Description("The item's key, such as SHIP-12.")] string item,
        [Description("A new title.")] string? title = null,
        [Description("A new description in Markdown; replaces the old one.")] string? description = null,
        [Description("The whole acceptance checklist, one line each; replaces the old one.")] IReadOnlyList<string>? acceptance_criteria = null,
        [Description("Story points.")] decimal? points = null,
        [Description(EstimateArgument.Description + " Empty clears it.")] string? estimate = null,
        [Description("The whole tag list; replaces the old one.")] IReadOnlyList<string>? tags = null,
        [Description("1 (highest) to 4.")] int? priority = null,
        [Description("A bug's severity, 1 (critical) to 4 (low).")] int? severity = null,
        [Description("A bug only: true when it was found before the release it belonged to went out (for example by your own review), false when it escaped.")] bool? found_before_release = null,
        [Description("A Feature only: the git branch its plan's agents push to, which their briefs name. Empty clears it.")] string? shared_branch = null,
        [Description("A Feature only: how it is measured. Parts left out keep their value, so {\"result\":{\"value\":\"62 a week\",\"on\":\"2026-11-30\",\"met\":true}} alone adds the result. A Feature without a measure needs all five parts: what, today, target, by and source. A new what or target drops an old met. An empty what clears the whole measure, whatever else is sent with it. A refusal's field names the part, such as measure.target.")] MeasureInput? measure = null,
        [Description("The parent's key, or none to detach it.")] string? parent = null,
        [Description("The revision you read. A stale write is refused as a conflict.")] int? expected_revision = null,
        [Description("Why you changed it. Added as a comment after the change.")] string? note = null,
        [Description(McpPayloadTargets.ArgumentDescription)] string? payload = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await itemResolver.ResolveAsync(item, ProjectRole.Member, cancellationToken: cancellationToken);
        var snapshot = await store.GetAsync(resolved.Id, cancellationToken);

        Guid? parentId = null;
        var detach = !string.IsNullOrWhiteSpace(parent) && NameMatcher.Same(parent, "none");
        if (!string.IsNullOrWhiteSpace(parent) && !detach)
        {
            parentId = (await itemResolver.ResolveAsync(parent, ProjectRole.Member, resolved.ProjectId, "parent", cancellationToken)).Id;
        }

        var parentChange = detach ? new FieldSet<Guid?>(null) : null;
        if (parentId is not null)
        {
            parentChange = new FieldSet<Guid?>(parentId);
        }

        var changes = new WorkItemChanges
        {
            Title = title is null ? null : new FieldSet<string>(title),
            Description = description is null ? null : new FieldSet<string>(description),
            AcceptanceCriteria = acceptance_criteria is null ? null : new FieldSet<IReadOnlyList<ChecklistItem>>(Rewrite(snapshot.AcceptanceCriteria, acceptance_criteria)),
            Points = points is null ? null : new FieldSet<decimal?>(points),
            EstimateTokens = EstimateArgument.Change(estimate, "estimate"),
            Tags = tags is null ? null : new FieldSet<IReadOnlyList<string>>(tags),
            Priority = priority is null ? null : new FieldSet<int>(priority.Value),
            Severity = severity is null ? null : new FieldSet<int?>(severity),
            FoundBeforeRelease = found_before_release is null ? null : new FieldSet<bool>(found_before_release.Value),
            SharedBranch = shared_branch is null ? null : new FieldSet<string?>(shared_branch),
            Measure = measure is null ? null : new FieldSet<FeatureMeasure?>(Measured(measure, snapshot.Measure)),
            Parent = parentChange,
        };
        var fields = StaleWrites.Fields(changes);
        if (fields.Count == 0)
        {
            throw ApiException.Validation("Say what to change: a title, description, acceptance criteria, points, estimate, tags, priority, severity, found before release, shared branch, measure or parent. To move or close it, use update_progress with state.");
        }

        var written = await writes.PatchAsync(resolved.Id, resolved.Key, changes, expected_revision ?? snapshot.Revision, expected_revision is not null, cancellationToken);

        var noteOutcome = string.IsNullOrWhiteSpace(note) ? null : await notes.AddAsync(resolved.Id, note, cancellationToken);

        var project = await support.ProjectOfAsync(resolved, cancellationToken);
        var after = await estimates.ForAsync(resolved.ProjectId, [resolved.Id], cancellationToken);
        var result = new RefineResult(
            project.Key, McpOpenUrls.WorkItem(await support.BaseUrlAsync(cancellationToken), project.Key, resolved.Key), resolved.Key,
            written.Revision, [.. written.Changes.Select(c => c.Field)], written.Notices, noteOutcome?.Added, noteOutcome?.Error,
            McpEstimate.From(after?[resolved.Id]));
        var summary = written.Changes.Count == 0 ? $"{resolved.Key} already had those values; nothing changed." : $"Updated {resolved.Key}: {string.Join(", ", result.Changed)}.";
        return CaptureSupport.Reply(result, noteOutcome is { Added: false } ? summary + " The note was not added: " + noteOutcome.Error : summary);
    }

    // An empty what clears the measure, whatever else was sent with it.
    private static FeatureMeasure? Measured(MeasureInput measure, FeatureMeasure? stored)
        => measure.What is { } what && string.IsNullOrWhiteSpace(what) ? null : measure.Over(stored);

    // The new lines, each keeping the Done flag of an old line with the same text (one old line answers one new line).
    private static ChecklistItem[] Rewrite(IReadOnlyList<ChecklistItem> old, IReadOnlyList<string> lines)
    {
        var remaining = old.ToList();
        return [.. lines.Select(line =>
        {
            var text = line.Trim();
            var match = remaining.FindIndex(o => o.Text == text);
            var done = match >= 0 && remaining[match].Done;
            if (match >= 0)
            {
                remaining.RemoveAt(match);
            }
            return new ChecklistItem(text, done);
        })];
    }
}
