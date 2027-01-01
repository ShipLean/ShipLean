namespace ShipLean.Contracts.Projects;

// DesignReviewEnabled is the effective value (Design on AND design review on), so a shell reader never shows design review while Design is off; the saved switch is on ProjectGeneralSettings.
public sealed record ProjectSummaryDto(Guid Id, string Key, string Name, ProjectRole Role, int MemberCount, bool IsOnlyAdmin, bool MeetingsEnabled, bool DesignEnabled = false, bool DesignReviewEnabled = false, bool RitualsEnabled = false, EstimateUnit EstimateUnit = EstimateUnit.Points, bool SprintsEnabled = true, bool FindingsEnabled = false);
