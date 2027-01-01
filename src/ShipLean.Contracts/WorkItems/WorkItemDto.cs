using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Screens;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Contracts.WorkItems;

// Everything the work item form, backlog and board cards show for one item. Markdown fields come with their rendered HTML.
// Goal, StatusLine, StatusVerified, Slug and StartedOn are a Feature's: Goal and StatusLine are "" and the rest null on other types.
// Health, HealthSet and Measure are a Feature's too (null elsewhere). Rollups and NeedsYou are set on Epics, Features and Stories (a Story's
// tasks); [] and null on the rest. NeedsYou is null when nothing waits on the caller. InspectionEnabled is whether the item
// page shows its Agent runs section (Inspection is on for the instance and the project). FoundBeforeRelease is a Bug's (SHIP-1398
// item D17): a bug found before release is not an escaping bug. False on every other type. StateLock is set while a board
// automation holds the item's state, else null.
public sealed record WorkItemDto(
    Guid Id,
    Guid ProjectId,
    string Key,
    int Number,
    TypeRef Type,
    string Title,
    string Description,
    string DescriptionHtml,
    IReadOnlyList<ChecklistItem> AcceptanceCriteria,
    string ReproSteps,
    string ReproStepsHtml,
    int? Severity,
    bool FoundBeforeRelease,
    StateRef State,
    UserRef? Assignee,
    UserRef? CreatedBy,
    UserRef? ChangedBy,
    SprintRef? Sprint,
    int Priority,
    decimal? Points,
    ParentRefDto? Parent,
    IReadOnlyList<string> Tags,
    BoardPositionDto Position,
    string BacklogOrder,
    IReadOnlyList<LinkDto> Links,
    IReadOnlyList<CausedRefDto> Caused,
    IReadOnlyList<ChildSummaryDto> Children,
    OriginalSystemDto? OriginalSystem,
    int Revision,
    DateTimeOffset CreatedAt,
    string CreatedAtLabel,
    DateTimeOffset ChangedAt,
    string ChangedAtLabel,
    string Goal,
    string StatusLine,
    StatusVerifiedDto? StatusVerified,
    string? Slug,
    DateOnly? StartedOn,
    string? StartedLabel,
    FeatureHealth? Health,
    HealthSetDto? HealthSet,
    FeatureMeasureDto? Measure,
    IReadOnlyList<RollupCountDto> Rollups,
    NeedsYouDto? NeedsYou,
    bool InspectionEnabled,
    TokenEstimateDto? Tokens = null,
    StateLockDto? StateLock = null);
