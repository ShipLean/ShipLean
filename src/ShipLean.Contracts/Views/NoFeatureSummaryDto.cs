using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Contracts.Views;

// The work with no Feature: parentless stories and bugs and parentless tasks, none Removed, whatever sprint they are on,
// and no action items. A Removed parent counts as no parent: a story or bug under a Removed Feature is here, and a task
// under a Removed story or bug is a loose task. The counts, points and Tokens are of the stories and bugs, as on
// TaskBoardFeatureDto, and in progress is state category InProgress or Resolved. LooseTasks counts the parentless tasks
// only, not the tasks under a story or bug.
public sealed record NoFeatureSummaryDto(
    int StoriesClosed,
    int StoriesInProgress,
    int StoriesTotal,
    decimal? PointsDone,
    decimal? PointsInProgress,
    decimal? PointsTotal,
    int LooseTasks,
    TokenTotalDto? Tokens = null);
