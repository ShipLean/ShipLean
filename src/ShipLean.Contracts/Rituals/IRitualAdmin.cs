namespace ShipLean.Contracts.Rituals;

// What a project admin does with rituals: the form, the schedule preview, create, edit and the switch. Every call checks project access,
// then the admin role, then the gate (rituals_disabled), then the body.
public interface IRitualAdmin
{
    // ritualId null: the form of a new ritual.
    Task<RitualFormDto> FormAsync(Guid projectId, Guid? ritualId, CancellationToken cancellationToken);

    Task<RitualSchedulePreviewDto> PreviewAsync(Guid projectId, RitualSchedule schedule, CancellationToken cancellationToken);

    // What CreateAsync would save, without saving: the same checks and refusals, then the schedule as PreviewAsync shows it.
    Task<RitualSchedulePreviewDto> CheckNewAsync(Guid projectId, RitualPutDto body, CancellationToken cancellationToken);

    Task<RitualCreatedDto> CreateAsync(Guid projectId, RitualPutDto body, CancellationToken cancellationToken);

    Task UpdateAsync(Guid projectId, Guid ritualId, RitualPutDto body, CancellationToken cancellationToken);

    Task SetEnabledAsync(Guid projectId, Guid ritualId, bool enabled, CancellationToken cancellationToken);
}
