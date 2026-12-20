using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals.Views;

// What people read and answer: the list, the menu mark, one ritual, its runs and one run, and an admin's seen, reply and stop on a run.
// Every call checks project access, then the role (admin for seen, reply and stop), then the gate (rituals_disabled), then the body.
// An unknown ritual or run, or one of another project, is not_found.
public interface IRitualViews
{
    Task<RitualListDto> ListAsync(Guid projectId, CancellationToken cancellationToken);

    Task<RitualMarkDto> MarkAsync(Guid projectId, CancellationToken cancellationToken);

    Task<RitualDto> GetAsync(Guid projectId, Guid ritualId, CancellationToken cancellationToken);

    // 20 at a time, newest first; before is a run id from a previous page's NextBefore.
    Task<RitualRunsDto> RunsAsync(Guid projectId, Guid ritualId, Guid? before, CancellationToken cancellationToken);

    Task<RitualRunDetailDto> RunAsync(Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken);

    // Marks the run and every older run of the ritual as seen.
    Task SeenAsync(Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken);

    // Throws conflict when the run isn't waiting for an answer.
    Task ReplyAsync(Guid projectId, Guid ritualId, Guid runId, string text, CancellationToken cancellationToken);

    // Throws conflict when the run isn't live.
    Task StopAsync(Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken);
}
