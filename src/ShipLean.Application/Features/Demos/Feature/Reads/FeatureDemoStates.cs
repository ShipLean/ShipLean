using ShipLean.Contracts;
using ShipLean.Contracts.Demos;

namespace ShipLean.Application.Features.Demos.Feature.Reads;

// TODO: a stand-in until the statuses are read from feature_demo: no Feature has a demo, a video or a link.
public sealed class FeatureDemoStates(IProjectAccess access) : IFeatureDemoStates
{
    public async Task<FeatureDemoStatus> StatusAsync(Guid featureId, CancellationToken cancellationToken = default)
    {
        await access.RequireAsync(ProjectItem.WorkItem, featureId, ProjectRole.Member, cancellationToken);
        return FeatureDemoStatus.None;
    }

    public async Task<FeatureDemoListDto> FinishedAsync(Guid projectId, bool withoutDemo, int limit, CancellationToken cancellationToken = default)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        return new FeatureDemoListDto(0, []);
    }

    public Task<IReadOnlyDictionary<Guid, FeatureDemoLinkDto>> LinksAsync(IReadOnlyCollection<Guid> featureIds, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyDictionary<Guid, FeatureDemoLinkDto>>(new Dictionary<Guid, FeatureDemoLinkDto>());
}
