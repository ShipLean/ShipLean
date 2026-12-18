using ShipLean.Contracts.Design;

namespace ShipLean.Application.Features.Design;

// TODO: replaced by the store that finds and adds the story tagged design-check-<id>.
public sealed class PlaceholderDesignCheckStories : IDesignCheckStories
{
    public Task<IReadOnlyDictionary<string, string>> OpenAsync(Guid projectId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());

    public Task<string> AddAsync(Guid projectId, DesignCheckDto check, string repo, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}
