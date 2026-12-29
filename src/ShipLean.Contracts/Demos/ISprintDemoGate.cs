namespace ShipLean.Contracts.Demos;

// The sprint demo waits for the sprint's retro analysis.
public interface ISprintDemoGate
{
    // True when an analysis of this sprint, not archived, was saved at or after the sprint was closed (any such analysis when the close time is unknown).
    Task<bool> IsReadyAsync(Guid sprintId, CancellationToken cancellationToken);

    // Starts the demo that waits for this sprint, once. It never throws. The analysis writer calls it after its store commits.
    Task ReleaseAsync(Guid projectId, Guid sprintId, CancellationToken cancellationToken);
}
