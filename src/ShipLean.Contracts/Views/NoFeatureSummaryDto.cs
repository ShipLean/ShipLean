namespace ShipLean.Contracts.Views;

// The work with no Feature: parentless stories and bugs and parentless tasks, none Removed, whatever sprint they are on,
// and no action items. The counts and points are of the stories and bugs, as on TaskBoardFeatureDto. LooseTasks counts the
// parentless tasks only, not the tasks under a story or bug.
public sealed record NoFeatureSummaryDto(
    int StoriesClosed,
    int StoriesTotal,
    decimal? PointsDone,
    decimal? PointsInProgress,
    decimal? PointsTotal,
    int LooseTasks);
