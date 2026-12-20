using ShipLean.Contracts;
using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals.Views;

// TODO: replaced by the views service, which reads the rituals, their runs and their sessions and answers reply, stop and seen.
public sealed class RitualViews(IProjectAccess access, IRitualsGate gate) : IRitualViews
{
    public async Task<RitualListDto> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return RitualPlaceholders.List;
    }

    public async Task<RitualMarkDto> MarkAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return RitualPlaceholders.Mark;
    }

    public async Task<RitualDto> GetAsync(Guid projectId, Guid ritualId, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return RitualPlaceholders.Ritual;
    }

    public async Task<RitualRunsDto> RunsAsync(Guid projectId, Guid ritualId, Guid? before, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return RitualPlaceholders.Runs;
    }

    public async Task<RitualRunDetailDto> RunAsync(Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken)
    {
        await RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return RitualPlaceholders.Run;
    }

    public async Task SeenAsync(Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken)
        => await RequireAsync(projectId, ProjectRole.Admin, cancellationToken);

    public async Task ReplyAsync(Guid projectId, Guid ritualId, Guid runId, string text, CancellationToken cancellationToken)
        => await RequireAsync(projectId, ProjectRole.Admin, cancellationToken);

    public async Task StopAsync(Guid projectId, Guid ritualId, Guid runId, CancellationToken cancellationToken)
        => await RequireAsync(projectId, ProjectRole.Admin, cancellationToken);

    private async Task RequireAsync(Guid projectId, ProjectRole role, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, role, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
    }
}
