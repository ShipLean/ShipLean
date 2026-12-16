namespace ShipLean.Contracts.IssueIntake;

// A project's GitHub issue intake settings (the Integrations tab) for other features. Callers check access first: Member to read, Admin to check or save.
public interface IProjectIssueIntake
{
    Task<IssueIntakeSettingsDto> GetAsync(Guid projectId, CancellationToken cancellationToken = default);

    // Throws what SaveAsync would throw for the same settings, and writes nothing.
    Task CheckAsync(Guid projectId, IssueIntakeSaveDto save, CancellationToken cancellationToken = default);

    Task<IssueIntakeSettingsDto> SaveAsync(Guid projectId, IssueIntakeSaveDto save, CancellationToken cancellationToken = default);
}
