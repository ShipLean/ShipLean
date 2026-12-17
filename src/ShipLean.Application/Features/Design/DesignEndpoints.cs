using Agoda.IoC.Core;
using ShipLean.Contracts;
using ShipLean.Contracts.Design;

namespace ShipLean.Application.Features.Design;

// What the Design endpoints do: the access check first, then the Design gate (inside the reads), then the read.
[RegisterPerRequest]
public sealed class DesignEndpoints(IProjectAccess access, IDesignMockupReads reads)
{
    public async Task<DesignMockupsDto> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return await reads.ListAsync(projectId, cancellationToken);
    }

    public async Task<FeatureMockupsDto> FeatureAsync(Guid projectId, string itemKey, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return await reads.FeatureAsync(projectId, itemKey, cancellationToken);
    }
}
