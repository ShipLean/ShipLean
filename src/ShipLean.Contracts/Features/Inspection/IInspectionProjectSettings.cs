namespace ShipLean.Contracts.Inspection;

// A project's Inspection settings (the Inspection tab) for other features. The access check is made here: Member to find, Admin to check or put.
public interface IInspectionProjectSettings
{
    // Null when Inspection is off for the instance.
    Task<InspectionProjectSettingsDto?> FindAsync(string projectKey, CancellationToken ct);

    // Throws what PutAsync would throw for the same settings, and writes nothing.
    Task CheckAsync(string projectKey, InspectionProjectSettingsDto request, CancellationToken ct);

    Task<InspectionProjectSettingsDto> PutAsync(string projectKey, InspectionProjectSettingsDto request, CancellationToken ct);
}
