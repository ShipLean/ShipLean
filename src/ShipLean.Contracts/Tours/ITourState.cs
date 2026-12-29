namespace ShipLean.Contracts.Tours;

// Whether guided tours run for a user, and which versions they have seen.
public interface ITourState
{
    Task<ToursDto> GetAsync(Guid userId, CancellationToken cancellationToken = default);
}
