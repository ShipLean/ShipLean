namespace ShipLean.WebApi.Tests.DesignReview.Agent;

public sealed record SentBatch(Guid FeatureId, string DesignName, Guid SenderId, string StartText, string PromptText);
