using ShipLean.Contracts.Views;

namespace ShipLean.Application.Features.Taskboard.NoFeature;

// The work with no Feature: the ids of its stories and bugs and of its loose tasks, and what the two add up to.
public sealed record NoFeatureItems(IReadOnlySet<Guid> StoryIds, IReadOnlySet<Guid> LooseTaskIds, NoFeatureSummaryDto Summary);
