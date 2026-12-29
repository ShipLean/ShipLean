namespace ShipLean.Contracts.Projects;

// The Sprints section. A saved body that leaves SprintNaming out (null) or EstimateUnit out (null) keeps the project's value; a read always carries them.
public sealed record ProjectForecastSettings(int VelocityWindow, decimal? VelocityOverride, SprintNaming? SprintNaming = null, EstimateUnit? EstimateUnit = null);
