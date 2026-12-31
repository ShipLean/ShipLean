namespace ShipLean.Application.Features.Taskboard.NoFeature;

// One story, bug or task with no parent, as NoFeatureWork reads it.
internal sealed record NoFeatureItem(Guid Id, string Type, string StateCategory, decimal? Points);
