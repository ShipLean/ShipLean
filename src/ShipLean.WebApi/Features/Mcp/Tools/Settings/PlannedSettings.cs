using ShipLean.Contracts.Usage;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// One section's change, worked out against the settings as they are now. Check throws what Save would throw and writes nothing. UsageEvent is the event the
// settings page counts for the same save, null where the page counts none. Tab is the settings page's tab that shows it.
public sealed record PlannedSettings(
    string Section, string Tab, SettingChanges Changes, IReadOnlyList<string> Notes, Func<CancellationToken, Task> Check, Func<CancellationToken, Task> Save, string? UsageEvent);
