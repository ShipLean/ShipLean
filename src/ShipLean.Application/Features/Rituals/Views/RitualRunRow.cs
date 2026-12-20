namespace ShipLean.Application.Features.Rituals.Views;

// One run with what its text and labels are built from: the run, its session (null for a run that did not start), the session's connection,
// the people named in it, and the one activity that matters for the session's state. Written by RitualViewSql.RunColumns.
internal sealed record RitualRunRow(
    Guid Id,
    string Trigger,
    DateTimeOffset? ScheduledFor,
    DateTimeOffset CreatedAt,
    string Outcome,
    string? Reason,
    int? MissedCount,
    int? LateLimitMinutes,
    DateTimeOffset? SeenAt,
    Guid? SessionId,
    string? SessionState,
    string? EndReason,
    string? EndDetail,
    DateTimeOffset? EndedAt,
    string? ConnectionName,
    string? StartedByName,
    string ActsAsName,
    string? ActivityText,
    string? Question,
    string? ClosingMessage,
    string? StoppedByName);
