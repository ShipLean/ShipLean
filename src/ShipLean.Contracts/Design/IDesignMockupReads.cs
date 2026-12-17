namespace ShipLean.Contracts.Design;

// Design › Mock-ups reads, for the web endpoints and MCP. Callers check IProjectAccess first; every method applies the Design gate itself.
public interface IDesignMockupReads
{
    // The project's live Features (Removed included) with at least one live marked file.
    Task<DesignMockupsDto> ListAsync(Guid projectId, CancellationToken cancellationToken = default);

    // One Feature's marked pages and screens. A key that is not a Feature of the project is not_found.
    Task<FeatureMockupsDto> FeatureAsync(Guid projectId, string itemKey, CancellationToken cancellationToken = default);

    // Per live Feature (or just itemKey's), the live files MockupFiles.CanMark accepts that are not marked.
    Task<IReadOnlyList<UnmarkedMockupFilesDto>> UnmarkedAsync(Guid projectId, string? itemKey = null, CancellationToken cancellationToken = default);
}
