using ShipLean.Application.Features.Demos.Reads;
using ShipLean.Contracts.Demos;

namespace ShipLean.Application.Features.Demos.Feature.Reads;

// A Feature demo's status, first match wins. Once the Feature is finished and a demo is asked for, the sprint demo's rule decides.
internal static class FeatureDemoStatusRule
{
    public static FeatureDemoStatus Decide(FeatureDemoRow row, SprintDemoSessionRow? session, bool sprintsEnabled, DateTimeOffset now)
    {
        if (session is { Live: true })
        {
            return FeatureDemoStatus.Working;
        }

        if (!row.Completed)
        {
            return row.HasVideo ? FeatureDemoStatus.Ready : FeatureDemoStatus.NotFinished;
        }

        // Sprints being on, a waiting remake will not start, so the old video is what there is.
        if (row.RequestedAt is null || (row.WaitsForAnalysis && sprintsEnabled && row.HasVideo))
        {
            return row.HasVideo ? FeatureDemoStatus.Ready : FeatureDemoStatus.None;
        }

        return SprintDemoStatusRule.Decide(Facts(row, session), now).Status switch
        {
            SprintDemoStatus.Blocked => FeatureDemoStatus.Blocked,
            // Its video file has been removed since the delivery, so there is no demo to call ready.
            SprintDemoStatus.Ready => row.HasVideo ? FeatureDemoStatus.Ready : FeatureDemoStatus.None,
            SprintDemoStatus.Failed => FeatureDemoStatus.Failed,
            _ => FeatureDemoStatus.Requested,
        };
    }

    // The sprint rule's facts for a finished Feature: finished stands for the sprint's closed.
    public static SprintDemoFacts Facts(FeatureDemoRow row, SprintDemoSessionRow? session, string? endReason = null, string? endDetail = null)
        => new(
            true, row.RequestedAt, row.BlockedMessage, session is { Live: true }, row.DeliveredAt, row.UploadExpiresAt, session?.State, session?.EndedAt,
            endReason, endDetail, session?.Message);
}
