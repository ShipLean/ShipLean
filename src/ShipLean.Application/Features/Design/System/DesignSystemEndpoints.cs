using Agoda.IoC.Core;
using ShipLean.Contracts;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Design;

// What the design system endpoints do: the access check first, then the Design gate (inside the reads), then the work.
[RegisterPerRequest]
public sealed class DesignSystemEndpoints(IProjectAccess access, IDesignGate gate, IDesignSystemReads reads, IDesignReader reader, IDesignCheckStories stories)
{
    public async Task<DesignSystemDto> GetAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return await reads.GetAsync(projectId, cancellationToken);
    }

    public async Task<DesignSystemDto> ReadAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        await reader.ReadAsync(projectId, cancellationToken);
        return await reads.GetAsync(projectId, cancellationToken);
    }

    public async Task<DesignCheckStoryDto> AddStoryAsync(Guid projectId, string checkId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        if (DesignCheckCatalogue.Find(checkId) is null)
        {
            throw ApiException.NotFound("There is no such check.");
        }

        var design = await reads.GetAsync(projectId, cancellationToken);
        var check = design.System?.Tiers.SelectMany(t => t.Checks).FirstOrDefault(c => c.Id == checkId);
        if (check is null || check.State != DesignCheckState.Fail)
        {
            throw ApiException.Conflict("This check doesn't fail.");
        }

        return new DesignCheckStoryDto(await stories.AddAsync(projectId, check, design.Source!.Repo, cancellationToken));
    }
}
