namespace ShipLean.Contracts.Demos;

// Status-only demo reads for callers outside the demo feature, such as the MCP tools. They open no files and never request a demo.
public interface ISprintDemoStates
{
    // The sprint's demo status by the Demo tab's rules (SprintDemoStatusRule).
    Task<SprintDemoStatus> StatusAsync(Guid sprintId, CancellationToken cancellationToken = default);

    // The project's most recently closed live sprint (rollover decided) that has never had a demo video delivered; null when there is none.
    Task<Guid?> NewestClosedWithoutVideoAsync(Guid projectId, CancellationToken cancellationToken = default);

    // True while the live sprint's demo is held until its retro analysis is saved.
    Task<bool> WaitsForAnalysisAsync(Guid sprintId, CancellationToken cancellationToken = default);
}
