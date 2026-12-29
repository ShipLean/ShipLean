using ShipLean.Contracts.Tours;

namespace ShipLean.TestSupport.Tours;

// Tours switched off: the default for every test host, so no test meets an overlay it did not ask for.
public sealed class NoTours : ITourState
{
    public Task<ToursDto> GetAsync(Guid userId, CancellationToken cancellationToken = default)
        => Task.FromResult(new ToursDto(Enabled: false, new Dictionary<string, int>()));
}
