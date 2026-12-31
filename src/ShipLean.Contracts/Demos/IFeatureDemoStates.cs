namespace ShipLean.Contracts.Demos;

// Status-only reads for callers outside the demo, such as the MCP tools and Design › Mock-ups. They open no files and never request a demo.
public interface IFeatureDemoStates
{
    Task<FeatureDemoStatus> StatusAsync(Guid featureId, CancellationToken cancellationToken = default);

    Task<FeatureDemoListDto> FinishedAsync(Guid projectId, bool withoutDemo, int limit, CancellationToken cancellationToken = default);

    // The demo link of each of the Features that has a video; the others are not in the result.
    // It checks no access: the caller must already have checked that the user may see these Features.
    Task<IReadOnlyDictionary<Guid, FeatureDemoLinkDto>> LinksAsync(IReadOnlyCollection<Guid> featureIds, CancellationToken cancellationToken = default);
}
