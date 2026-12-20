using ShipLean.Contracts;
using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals.Admin;

// TODO: replaced by the admin service, which validates the body, stores the ritual and publishes RitualChanged.
public sealed class RitualAdmin(IProjectAccess access, IRitualsGate gate) : IRitualAdmin
{
    public async Task<RitualFormDto> FormAsync(Guid projectId, Guid? ritualId, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, cancellationToken);
        return RitualPlaceholders.Form(ritualId);
    }

    public async Task<RitualSchedulePreviewDto> PreviewAsync(Guid projectId, RitualSchedule schedule, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, cancellationToken);
        return RitualPlaceholders.Preview;
    }

    public async Task<RitualCreatedDto> CreateAsync(Guid projectId, RitualPutDto body, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, cancellationToken);
        return RitualPlaceholders.Created;
    }

    public async Task UpdateAsync(Guid projectId, Guid ritualId, RitualPutDto body, CancellationToken cancellationToken)
        => await RequireAsync(projectId, cancellationToken);

    public async Task SetEnabledAsync(Guid projectId, Guid ritualId, bool enabled, CancellationToken cancellationToken)
        => await RequireAsync(projectId, cancellationToken);

    private async Task RequireAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Admin, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
    }
}
