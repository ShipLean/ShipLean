using ShipLean.Contracts.Usage;

namespace ShipLean.Contracts.Projects;

// The settings page's document (General, Members, Sprints & forecast, States) for other features. Callers check access first: Member to read, Admin to
// check or save. Members can be read here and never changed.
public interface IProjectSettings
{
    // Throws ApiException.NotFound (unknown project).
    Task<ProjectSettingsDto> GetAsync(Guid projectId, CancellationToken cancellationToken = default);

    // What switching to tokens would act on: the items whose ctx: tag becomes their estimate, and those whose points are hidden.
    Task<EstimateSwitchDto> EstimateSwitchAsync(Guid projectId, CancellationToken cancellationToken = default);

    // Throws what SaveAsync would throw for the same change, and writes nothing. A conflict with a write that lands in between is only found by the save.
    Task CheckAsync(Guid projectId, ProjectSettingsChange change, CancellationToken cancellationToken = default);

    // The settings page's save, with the members left as they are.
    Task<ProjectSettingsDto> SaveAsync(Guid projectId, ProjectSettingsChange change, UsageSurface surface, CancellationToken cancellationToken = default);
}
