using Agoda.IoC.Core;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Usage;

// A link to a board, on an Epic or Feature page or on the Task boards page, was clicked. The caller must be a member of the project (which also
// stamps the usage scope); then the event is tracked. Nothing here waits on delivery, and the event carries no key.
[RegisterPerRequest]
public sealed class BoardLinkUsage(IProjectAccess access, ICurrentUser currentUser, IUsageEvents events, TimeProvider time)
{
    private static readonly HashSet<string> Origins = new(StringComparer.Ordinal) { "epicFields", "featureFields", "featureStories", "taskBoards" };

    public async Task OpenedAsync(Guid projectId, BoardOpenedFromItemDto opened, CancellationToken cancellationToken)
    {
        var started = time.GetTimestamp();
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        if (!Origins.Contains(opened.From))
        {
            throw ApiException.Validation("From must be epicFields, featureFields, featureStories or taskBoards.", "from");
        }
        events.Track(new UsageEvent(
            UsageEventNames.BoardOpenedFromItem,
            UsageSurface.Web,
            UsageActor.ForUser(currentUser.Id),
            projectId,
            1,
            UsageOutcome.Ok,
            null,
            (long)time.GetElapsedTime(started).TotalMilliseconds,
            "api:ProjectUsage.BoardOpenedFromItem",
            time.GetUtcNow(),
            new Dictionary<string, object> { [UsageProps.From] = opened.From }));
    }
}
