using Agoda.IoC.Core;
using ShipLean.Contracts;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Usage;

// A same-project ticket key in a story or task description was opened. The caller must be a member of the project
// (which also stamps the usage scope); then the event is tracked. Nothing here waits on delivery, and the event
// carries no key and no description text.
[RegisterPerRequest]
public sealed class DescriptionTicketUsage(IProjectAccess access, ICurrentUser currentUser, IUsageEvents events, TimeProvider time)
{
    public async Task OpenedAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var started = time.GetTimestamp();
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        events.Track(new UsageEvent(
            UsageEventNames.DescriptionTicketOpened,
            UsageSurface.Web,
            UsageActor.ForUser(currentUser.Id),
            projectId,
            1,
            UsageOutcome.Ok,
            null,
            (long)time.GetElapsedTime(started).TotalMilliseconds,
            "api:ProjectUsage.DescriptionTicketOpened",
            time.GetUtcNow(),
            new Dictionary<string, object>()));
    }
}
