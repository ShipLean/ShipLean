namespace ShipLean.Contracts.Design;

public interface IDesignCheckStories
{
    // Check id to the key of its newest story that is neither Completed nor Removed.
    Task<IReadOnlyDictionary<string, string>> OpenAsync(Guid projectId, CancellationToken cancellationToken = default);

    // The open story's key, or a new story's. The caller has checked that the check fails.
    Task<string> AddAsync(Guid projectId, DesignCheckDto check, string repo, CancellationToken cancellationToken = default);
}
