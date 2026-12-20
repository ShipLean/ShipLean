namespace ShipLean.Contracts.Rituals;

// GET api/projects/{projectId}/rituals/{ritualId}. Cron is the stored UTC cron. FirstRunLabel is null before the first run.
public sealed record RitualDto(
    Guid Id,
    string Name,
    string Prompt,
    bool Enabled,
    bool CanManage,
    string ScheduleText,
    string ZoneLabel,
    string Cron,
    IReadOnlyList<RitualNextRunDto> NextRuns,
    RitualRunsAsDto RunsAs,
    RitualConnectionDto Connection,
    int RunCount,
    string? FirstRunLabel);
