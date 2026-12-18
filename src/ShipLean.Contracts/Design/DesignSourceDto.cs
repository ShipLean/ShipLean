namespace ShipLean.Contracts.Design;

// Sha is 8 characters. Labels are DisplayDate in the viewer's zone. Sha, CommitUrl and CommittedLabel are null before a reading; ReadLabel before any look.
public sealed record DesignSourceDto(string Repo, string RepoUrl, string Branch, string ManifestPath, string ManifestUrl, string? Sha, string? CommitUrl, string? CommittedLabel, string? ReadLabel);
