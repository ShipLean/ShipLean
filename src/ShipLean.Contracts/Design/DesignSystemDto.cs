namespace ShipLean.Contracts.Design;

// System is set for Ok and Stale. SetupPrompt is set for NoManifest and Broken.
public sealed record DesignSystemDto(DesignSystemStatus Status, DesignSourceDto? Source, DesignProblemDto? Problem, string? SetupPrompt, DesignSystemDetailDto? System);
