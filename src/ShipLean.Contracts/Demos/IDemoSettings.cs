namespace ShipLean.Contracts.Demos;

public interface IDemoSettings
{
    Task<ProjectDemoSettingsDto> GetAsync(Guid projectId, CancellationToken cancellationToken = default);

    // Throws what SaveAsync would throw for the same settings, and writes nothing.
    Task CheckAsync(Guid projectId, ProjectDemoSettingsPut settings, CancellationToken cancellationToken = default);

    Task<ProjectDemoSettingsDto> SaveAsync(Guid projectId, ProjectDemoSettingsPut settings, CancellationToken cancellationToken = default);
}
