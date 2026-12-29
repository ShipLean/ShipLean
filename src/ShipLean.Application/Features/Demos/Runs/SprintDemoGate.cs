using ShipLean.Contracts.Demos;

namespace ShipLean.Application.Features.Demos.Runs;

// TODO: replace "always ready" and the empty release with the check for a saved retro analysis and the start of the demo that waits for it.
public sealed class SprintDemoGate : ISprintDemoGate
{
    public Task<bool> IsReadyAsync(Guid sprintId, CancellationToken cancellationToken) => Task.FromResult(true);

    public Task ReleaseAsync(Guid projectId, Guid sprintId, CancellationToken cancellationToken) => Task.CompletedTask;
}
