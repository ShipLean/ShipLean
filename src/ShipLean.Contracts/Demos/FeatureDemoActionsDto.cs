namespace ShipLean.Contracts.Demos;

// CreateLabel is the button's words ("Create demo", "Create demo again", "Remake demo"). CreateWarning is as on SprintDemoActionsDto.
public sealed record FeatureDemoActionsDto(bool CanCreate, string CreateLabel, string? CreateBlockedMessage, string? CreateWarning, bool CanRetryYouTube);
