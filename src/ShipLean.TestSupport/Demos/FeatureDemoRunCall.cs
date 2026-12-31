namespace ShipLean.TestSupport.Demos;

// One call of FakeFeatureDemoRuns. The last three are null for the button.
public sealed record FeatureDemoRunCall(Guid FeatureId, string? BaseUrl = null, string? AgentStamp = null, Guid? AuthorizationId = null);
