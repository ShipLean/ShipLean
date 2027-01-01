using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Contracts.Views;

// The work with no Feature: stories and bugs with no live Feature above them at any depth, as in the backlog, and parentless
// tasks. None is Removed or in an intake (Triage) state, there are no action items, and the sprint does not matter. A story or
// bug under a Removed Feature is here unless a live Feature is above that one. A task under a Removed story or bug is a loose
// task. The counts, points and Tokens are of the stories and bugs, as on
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
