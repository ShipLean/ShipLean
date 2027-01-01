using Dapper;
using Npgsql;
using ShipLean.Application.Features.Demos.Reads;
using ShipLean.Application.Markdown;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts.Views.Timeline;
using ShipLean.Core;

namespace ShipLean.Application.Features.Demos.Feature.Reads;

// The Demo page's and section's read. It answers whatever the sprints setting is; who may ask for a demo is FeatureDemoEligibility's.
// The session's end reason and detail reach the band as AgentSessionVisibility lets the viewer's project role see them.
public sealed class FeatureDemoReader(
    IProjectAccess access,
    NpgsqlDataSource dataSource,
    ISprintsGate sprints,
    IFeatureDemoGate gate,
    IAttachmentStore attachments,
    MarkdownRenderer renderer,
    IAgentSessionStarter sessions,
    IProjectAgentSettings agentSettings,
    IAgentConnectionWarnings warnings,
    IFeatureTimelineReads timelines,
    TimeProvider time,
    IViewerZone viewerZone) : IFeatureDemoReader
{
    public async Task<FeatureDemoDto> GetAsync(Guid featureId, CancellationToken cancellationToken = default)
    {
        var (projectId, role) = await access.RequireAsync(ProjectItem.WorkItem, featureId, ProjectRole.Member, cancellationToken);
        var now = time.GetUtcNow();
        var zone = viewerZone.Zone;
        FeatureDemoRow row;
        SprintDemoSessionRow? session;
        IReadOnlyDictionary<Guid, DemoFileRow> files;
        IReadOnlyList<FeatureDemoCoveredDto> covered;
        string? baseUrl;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            row = await connection.QuerySingleOrDefaultAsync<FeatureDemoRow>(new CommandDefinition(
                $"SELECT {FeatureDemoRow.Columns} {FeatureDemoRow.From} WHERE w.id = @featureId AND w.type = 'feature'",
                new { featureId }, cancellationToken: cancellationToken)) ?? throw ApiException.NotFound("Feature not found.");
            session = row.DemoWorkItemId is { } itemId ? await SprintDemoLatestSession.ReadAsync(connection, itemId, cancellationToken) : null;
            files = await DemoReplyParts.FilesAsync(connection, row, cancellationToken);
            covered = await FeatureDemoCoveredRead.ReadAsync(connection, row, cancellationToken);
            baseUrl = await connection.ExecuteScalarAsync<string?>(new CommandDefinition("SELECT base_url FROM instance_settings", cancellationToken: cancellationToken));
        }

        var sprintsEnabled = await sprints.IsEnabledAsync(projectId, cancellationToken);
        var live = session is { Live: true };
        var status = FeatureDemoStatusRule.Decide(row, session, sprintsEnabled, now);
        var parts = new DemoReplyParts(attachments, renderer, zone, now);
        var run = parts.Run(row, session, sayJustNow: true);
        var video = parts.Video(row, files);
        var chaptersFile = await parts.ChaptersFileAsync(row, files, cancellationToken);
        var youTube = parts.YouTube(row);

        var refused = FeatureDemoEligibility.ForButton(new FeatureDemoEligibilityFacts(
            sprintsEnabled, row.Completed, live, await sessions.PlanProjectAsync(projectId, null, cancellationToken), !string.IsNullOrWhiteSpace(baseUrl), false));
        // A waiting demo whose analysis is already saved lost its start, so the button works again.
        var waiting = status == FeatureDemoStatus.Blocked && row.WaitsForAnalysis && !sprintsEnabled
            && !await gate.IsReadyAsync(featureId, cancellationToken);

        var (band, said) = Band(row, session, status, role, video, run, refused?.Message, now);
        var actions = new FeatureDemoActionsDto(
            refused is null && !waiting,
            CreateLabel(status, video),
            waiting ? null : refused?.Message,
            await DemoReplyParts.ConnectionWarningAsync(agentSettings, warnings, projectId, cancellationToken),
            row.YouTubeState == "failed" && row.HasVideo);
        var stories = covered.Where(c => c.Type != WorkItemTypeId.Feature).ToList();
        return new FeatureDemoDto(
            row.Key,
            row.Title,
            new StateRef(row.StateId, row.StateName, row.Category),
            !sprintsEnabled || row.HasVideo,
            status,
            band,
            run,
            video,
            DemoReplyParts.ChapterDtos(DemoReplyParts.ChaptersOf(chaptersFile)),
            await parts.ScriptAsync(row, files, cancellationToken),
            youTube,
            actions,
            said,
            // Not while a remake is working or has failed over an old video: the warning is about the demo the page calls ready.
            status == FeatureDemoStatus.Ready && chaptersFile?.Analytics == DemoAnalytics.Unreachable ? SprintDemoLabels.AnalyticsUnreadable : null,
            row.Completed ? DisplayDate.ShortDay(row.StateChangedAt, now, zone) : null,
            await BuiltInAsync(row, cancellationToken),
            stories.Count(s => s.State.Category == StateCategory.Completed),
            stories.Count,
            row.FromBeforeReopen,
            covered,
            // TODO: filled from the chapters file's features and the thumbnail column once delivery stores the thumbnail.
            []);
    }

    private static string CreateLabel(FeatureDemoStatus status, SprintDemoVideoDto? video)
    {
        if (status == FeatureDemoStatus.Failed)
        {
            return "Create demo again";
        }

        return video is null || status == FeatureDemoStatus.Blocked ? "Create demo" : "Remake demo";
    }

    private (FeatureDemoBandDto Band, SprintDemoAgentSaidDto? Said) Band(
        FeatureDemoRow row, SprintDemoSessionRow? session, FeatureDemoStatus status, ProjectRole role, SprintDemoVideoDto? video, SprintDemoRunDto? run,
        string? blocked, DateTimeOffset now)
    {
        switch (status)
        {
            case FeatureDemoStatus.NotFinished:
                return (FeatureDemoBands.NotFinished(), null);
            case FeatureDemoStatus.None:
                return (FeatureDemoBands.None(row.Title, blocked), null);
            case FeatureDemoStatus.Requested:
                return (FeatureDemoBands.Requested(run?.RequestedByLabel), null);
            case FeatureDemoStatus.Working:
                return (FeatureDemoBands.Working(run?.RequestedByLabel), null);
            case FeatureDemoStatus.Blocked:
                return (FeatureDemoBands.Blocked(row.BlockedMessage!), null);
            case FeatureDemoStatus.Failed:
                var end = session is null ? null : AgentSessionVisibility.Apply(session.EndReason, session.EndDetail, null, role);
                var facts = FeatureDemoStatusRule.Facts(row, session, end?.EndReason, end?.EndDetail);
                var said = SprintDemoStatusRule.Said(facts, now);
                return (FeatureDemoBands.Failed(SprintDemoStatusRule.Decide(facts, now).Message!, said), said);
            default:
                return (ReadyBand(row, video, now), null);
        }
    }

    private FeatureDemoBandDto ReadyBand(FeatureDemoRow row, SprintDemoVideoDto? video, DateTimeOffset now)
    {
        if (!row.Completed)
        {
            return FeatureDemoBands.Reopened(row.DeliveredAt is { } delivered ? DisplayDate.ShortDay(delivered, now, viewerZone.Zone) : null);
        }

        return row.FromBeforeReopen ? FeatureDemoBands.FinishedAgain(video?.DeliveredLabel) : FeatureDemoBands.Ready(row.Title, video?.DeliveredLabel);
    }

    // The timeline's gap from work started to finished; null while unfinished, or when no task was ever started.
    private async Task<string?> BuiltInAsync(FeatureDemoRow row, CancellationToken cancellationToken)
    {
        if (!row.Completed)
        {
            return null;
        }

        var timeline = await timelines.ReadUtcAsync(row.ProjectId, row.Id, cancellationToken);
        // A Feature can be finished before its first task starts: that gap is negative and says nothing about how long the work took.
        return timeline.Gaps.FirstOrDefault(gap => gap.From == KeyDatePoint.ExecutionStarted && !gap.SoFar) is { Days: >= 0 } built ? built.Label : null;
    }
}
