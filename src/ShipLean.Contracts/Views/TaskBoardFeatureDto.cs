using ShipLean.Contracts.Refs;

namespace ShipLean.Contracts.Views;

// One unfinished Feature that is not under another Feature. FeaturesUnder and the counts cover the Features under it too.
// The counts are of stories and bugs; points are theirs, never a task's, and null when none of them has points.
public sealed record TaskBoardFeatureDto(
    string Key,
    string Title,
    StateRef State,
    int FeaturesUnder,
    int StoriesClosed,
    int StoriesTotal,
    decimal? PointsDone,
    decimal? PointsInProgress,
    decimal? PointsTotal);
