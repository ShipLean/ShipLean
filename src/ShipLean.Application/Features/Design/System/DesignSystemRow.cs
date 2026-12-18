using ShipLean.Contracts.Design;

namespace ShipLean.Application.Features.Design;

// One row per project. Status is never NoRepository or NotRead: those are answers, not stored states. A row with ReadAt null was only
// claimed, never read; the reads treat it as NotRead. A row whose RepoUrl or Branch differs from the project's setting counts as absent.
public sealed record DesignSystemRow(
    Guid ProjectId, string RepoUrl, string Branch, DesignSystemStatus Status, string? Problem, string? ProblemSha, string? HeadSha,
    string? Sha, DateTimeOffset? CommittedAt, DateTimeOffset? ReadAt, DesignReading? Reading, int? RulesVersion,
    DateTimeOffset? NextReadAt, DateTimeOffset? LeaseUntil);
