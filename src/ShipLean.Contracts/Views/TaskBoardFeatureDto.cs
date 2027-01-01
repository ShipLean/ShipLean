using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Contracts.Views;

// One unfinished Feature with no unfinished Feature above it: a Feature under a finished one is listed, so nothing unfinished
// disappears. A Removed parent counts as no parent. FeaturesUnder and the counts cover the Features under it too.
// The counts are of stories and bugs (and any action item filed under the Feature, as its board shows it); in progress is state category InProgress or Resolved. Points are theirs, never a task's,
// and null when none of them has points. Tokens is as on FeatureBoardHeaderDto: filled in a token project, where the points
// are null.
public sealed record TaskBoardFeatureDto(
    string Key,
    string Title,
    StateRef State,
    int FeaturesUnder,
    int StoriesClosed,
    int StoriesInProgress,
    int StoriesTotal,
    decimal? PointsDone,
    decimal? PointsInProgress,
    decimal? PointsTotal,
    TokenTotalDto? Tokens = null);
