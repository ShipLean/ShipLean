using ShipLean.Contracts.Demos;

namespace ShipLean.TestSupport.Demos;

// IFeatureDemoStates over what a test sets: a Feature with no status set is None, and only the Features in Links have a link.
public sealed class FakeFeatureDemoStates : IFeatureDemoStates
{
    public IReadOnlyDictionary<Guid, FeatureDemoStatus> Statuses { get; set; } = new Dictionary<Guid, FeatureDemoStatus>();

    public IReadOnlyDictionary<Guid, FeatureDemoLinkDto> Links { get; set; } = new Dictionary<Guid, FeatureDemoLinkDto>();

    public FeatureDemoListDto Finished { get; set; } = new(0, []);

    public void Clear()
    {
        Statuses = new Dictionary<Guid, FeatureDemoStatus>();
        Links = new Dictionary<Guid, FeatureDemoLinkDto>();
        Finished = new(0, []);
    }

    public Task<FeatureDemoStatus> StatusAsync(Guid featureId, CancellationToken cancellationToken = default)
        => Task.FromResult(Statuses.GetValueOrDefault(featureId, FeatureDemoStatus.None));

    public Task<FeatureDemoListDto> FinishedAsync(Guid projectId, bool withoutDemo, int limit, CancellationToken cancellationToken = default)
        => Task.FromResult(Finished);

    public Task<IReadOnlyDictionary<Guid, FeatureDemoLinkDto>> LinksAsync(IReadOnlyCollection<Guid> featureIds, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyDictionary<Guid, FeatureDemoLinkDto>>(
            Links.Where(link => featureIds.Contains(link.Key)).ToDictionary(link => link.Key, link => link.Value));
}
