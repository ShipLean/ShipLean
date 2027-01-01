using Dapper;
using Npgsql;
using ShipLean.Application.Markdown;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Backlog;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Sprints;

namespace ShipLean.Application.Features.Demos.Reads;

// K4 and K6's read: the sprint's row, its latest session, the files its pointers name (each opened once), and the features its chapters name.
// The latest session's end reason and detail reach the status rule as AgentSessionVisibility lets the viewer's project role see
// them (C3). CreateWarning is the project connection's last-delivery warning (IAgentConnectionWarnings), whenever one is set.
public sealed class SprintDemoReader(
    NpgsqlDataSource dataSource,
    IAttachmentStore attachments,
    MarkdownRenderer renderer,
    IAgentSessionStarter sessions,
    IProjectAccess access,
    IProjectAgentSettings agentSettings,
    IAgentConnectionWarnings warnings,
    TimeProvider time,
    IViewerZone viewerZone,
    ISprintMetrics metrics,
    ISprintFeatureReads sprintFeatures) : ISprintDemoReader
{
    private const string LiveSessionMessage = "An agent session is already making this demo.";

    public async Task<SprintDemoDto> GetAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow();
        SprintDemoRow row;
        SprintDemoSessionRow? session;
        IReadOnlyDictionary<Guid, DemoFileRow> files;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            row = await connection.QuerySingleOrDefaultAsync<SprintDemoRow>(new CommandDefinition(
                $"SELECT {SprintDemoRow.Columns} {SprintDemoRow.From} WHERE s.id = @sprintId", new { sprintId }, cancellationToken: cancellationToken))
                ?? throw ApiException.NotFound("That sprint was not found.");
            session = row.DemoWorkItemId is { } itemId ? await SprintDemoLatestSession.ReadAsync(connection, itemId, cancellationToken) : null;
            files = await DemoReplyParts.FilesAsync(connection, row, cancellationToken);
        }

        var live = session is { Live: true };
        var role = await access.RequireAsync(row.ProjectId, ProjectRole.Member, cancellationToken);
        var end = session is null || live ? null : AgentSessionVisibility.Apply(session.EndReason, session.EndDetail, null, role);
        var facts = new SprintDemoFacts(
            row.Closed, row.RequestedAt, row.BlockedMessage, live, row.DeliveredAt, row.UploadExpiresAt, session?.State, session?.EndedAt, end?.EndReason, end?.EndDetail,
            session?.Message);
        var (status, message) = SprintDemoStatusRule.Decide(facts, now);

        var parts = new DemoReplyParts(attachments, renderer, viewerZone.Zone, now);
        var chaptersFile = await parts.ChaptersFileAsync(row, files, cancellationToken);
        var chapters = DemoReplyParts.ChaptersOf(chaptersFile);
        // Not while a remake is working or has failed over an old video: the warnings are about the demo the tab calls ready.
        var ready = status == SprintDemoStatus.Ready;
        var analyticsUnreadable = ready && chaptersFile?.Analytics == DemoAnalytics.Unreachable;
        var video = parts.Video(row, files);
        return new SprintDemoDto(
            row.Id,
            row.Name,
            status,
            message,
            parts.Run(row, session, sayJustNow: false),
            video,
            DemoReplyParts.ChapterDtos(chapters),
            await FeaturesAsync(row, chapters, cancellationToken),
            await parts.ScriptAsync(row, files, cancellationToken),
            parts.YouTube(row, ready),
            await ActionsAsync(row, live, cancellationToken),
            await NumbersAsync(row.Id, cancellationToken),
            SprintDemoStatusRule.Said(facts, now),
            analyticsUnreadable ? SprintDemoLabels.AnalyticsUnreadable : null,
            // TODO: filled from the chapters file's features and the thumbnail column once delivery stores the thumbnail.
            []);
    }

    private async Task<SprintDemoNumbersDto> NumbersAsync(Guid sprintId, CancellationToken cancellationToken)
    {
        var figures = await metrics.GetSprintAsync(sprintId, cancellationToken);
        var features = await sprintFeatures.FeaturesAsync(sprintId, cancellationToken);
        return new SprintDemoNumbersDto(figures.Committed, figures.Completed, features.Count);
    }

    // The distinct feature keys of the chapters in chapter order, joined to the project's items in one query; an item in a removed state is left out.
    private async Task<IReadOnlyList<SprintDemoFeatureDto>> FeaturesAsync(SprintDemoRow row, IReadOnlyList<DemoChapterJson> chapters, CancellationToken cancellationToken)
    {
        string[] keys = [.. chapters.Select(c => c.FeatureKey).OfType<string>().Distinct()];
        if (keys.Length == 0)
        {
            return [];
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var found = (await connection.QueryAsync<FeatureRow>(new CommandDefinition(
            """
            SELECT w.key, w.title, st.id AS stateId, st.name AS stateName, st.category AS stateCategory
            FROM work_item w JOIN state st ON st.id = w.state_id
            WHERE w.project_id = @projectId AND w.key = ANY(@keys) AND st.category <> 'removed'
            """,
            new { projectId = row.ProjectId, keys }, cancellationToken: cancellationToken))).ToDictionary(f => f.Key);
        return [.. keys.Where(found.ContainsKey).Select(key => found[key]).Select(f => new SprintDemoFeatureDto(
            f.Key, f.Title, new StateRef(f.StateId, f.StateName, Enum.Parse<StateCategory>(f.StateCategory, ignoreCase: true)), $"/p/{row.ProjectKey}/items/{f.Key}"))];
    }

    private async Task<SprintDemoActionsDto> ActionsAsync(SprintDemoRow row, bool live, CancellationToken cancellationToken)
    {
        var retry = row.YouTubeState == "failed" && row.VideoAttachmentId is not null;
        var warning = await DemoReplyParts.ConnectionWarningAsync(agentSettings, warnings, row.ProjectId, cancellationToken);
        if (!row.Closed)
        {
            return new SprintDemoActionsDto(false, SprintDemoStatusRule.CloseFirst, retry, warning);
        }

        if (live)
        {
            return new SprintDemoActionsDto(false, LiveSessionMessage, retry, warning);
        }

        return await sessions.PlanProjectAsync(row.ProjectId, null, cancellationToken) is { } block
            ? new SprintDemoActionsDto(false, AgentStartMessages.For(block), retry, warning)
            : new SprintDemoActionsDto(true, null, retry, warning);
    }

    private sealed record FeatureRow(string Key, string Title, Guid StateId, string StateName, string StateCategory);
}
