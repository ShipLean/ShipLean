namespace ShipLean.Contracts.Views.InspectionMetrics;

// One shown period (a sprint, or a week while sprints are off), oldest first: its days, calendar quarter (by end date), whether it is running (drawn dashed, so far), its
// lead-time numbers over the tasks whose lead time ended in it, a dot per such task for the chart, and its escaping bugs (QK3: null
// exactly when the project has no live bug at all).
public sealed record InspectionPeriodDto(
    Guid Id,
    string Name,
    string ShortName,
    DateOnly StartDate,
    DateOnly EndDate,
    string DatesLabel,
    string Quarter,
    bool InProgress,
    LeadTimeStatsDto LeadTime,
    IReadOnlyList<InspectionDotDto> Dots,
    InspectionQualityStatsDto? Quality);
