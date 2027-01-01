namespace ShipLean.Contracts.Views;

// GET of the Task boards list.
public sealed record TaskBoardsDto(IReadOnlyList<TaskBoardFeatureDto> Features, NoFeatureSummaryDto NoFeature);
