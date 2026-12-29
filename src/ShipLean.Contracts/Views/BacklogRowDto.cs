using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.Contracts.Screens;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Contracts.Views;

// One row for every mode. Kind says what the row is. On a NoParentGroup row Id is Guid.Empty, Key is empty, Title is "No parent",
// and Type, State, Points, Parent and Sprint are null. Group counts are filtered: Rollups and ChildPoints on a Group or NoParentGroup row
// count the children that pass the view's filter (ChildPoints sums the open and closed points of the filtered stories and bugs; the header labels it "Σ pts"). Depth is the indent in tree mode (0 in list and planning). Rank restarts in each planning section
// (null on a tree group row). Rollups, ChildPoints and SumWarn are set on Features, Epics and the NoParentGroup row (SumWarn false there), empty / null / false on the rest.
// The sprint counts on Rollups (InCurrentSprint, InOtherSprint) come from the tree roll-up; the NoParentGroup rows, counted in C#
// from the rows they head, send 0 and 0. Health is a Feature row's (null elsewhere); NeedsYou is null when nothing waits on the caller;
// BlockedBy holds the keys of open blocked-by links, [] when none. StateLock is set while a board automation holds the row's state.
// It is null on a Group or NoParentGroup row, which only shows the state.
public sealed record BacklogRowDto(
    BacklogRowKind Kind,
    Guid Id,
    string Key,
    TypeRef? Type,
    string Title,
    StateRef? State,
    UserRef? Assignee,
    decimal? Points,
    decimal? ChildPoints,
    bool SumWarn,
    SprintRef? Sprint,
    ParentRefDto? Parent,
    int Depth,
    int? Rank,
    IReadOnlyList<CardTagDto> Tags,
    IReadOnlyList<RollupCountDto> Rollups,
    int Revision,
    FeatureHealth? Health,
    NeedsYouDto? NeedsYou,
    IReadOnlyList<string> BlockedBy,
    TokenEstimateDto? Tokens = null,
    StateLockDto? StateLock = null);
