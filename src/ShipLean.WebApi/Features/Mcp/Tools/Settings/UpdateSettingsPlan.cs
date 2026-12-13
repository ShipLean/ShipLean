namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// What update_project_settings' preview seals: a digest of the arguments, and one of what the preview showed. The apply works the preview out again, so
// a setting that changed in between (an old value, or how many items a removed state holds) no longer matches and is refused.
internal sealed record UpdateSettingsPlan(string Arguments, string Preview);
