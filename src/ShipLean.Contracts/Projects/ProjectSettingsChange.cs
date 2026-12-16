namespace ShipLean.Contracts.Projects;

// The settings document without its members: what a caller that must not touch membership can save. The fields are whole sections, as in ProjectSettingsPut.
public sealed record ProjectSettingsChange(ProjectGeneralPut General, ProjectForecastSettings Sprints, StateChanges States);
