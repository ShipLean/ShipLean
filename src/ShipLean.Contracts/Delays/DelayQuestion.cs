namespace ShipLean.Contracts.Delays;

public sealed record DelayQuestion(Guid FeatureId, FeatureDelayKind Kind, Guid QuestionId);
