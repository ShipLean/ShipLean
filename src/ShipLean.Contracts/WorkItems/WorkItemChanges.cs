using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Screens;

namespace ShipLean.Contracts.WorkItems;

// The editable fields of a work item, each null (unchanged) or a FieldSet. Links are added and removed, never replaced.
public sealed record WorkItemChanges
{
    public FieldSet<string>? Title { get; init; }

    public FieldSet<string>? Description { get; init; }

    public FieldSet<IReadOnlyList<ChecklistItem>>? AcceptanceCriteria { get; init; }

    public FieldSet<string>? ReproSteps { get; init; }

    public FieldSet<int?>? Severity { get; init; }

    // Bug only (SHIP-1398 item D17): the bug was found before the release it belonged to went out, so it did not escape.
    public FieldSet<bool>? FoundBeforeRelease { get; init; }

    public FieldSet<Guid>? State { get; init; }

    public FieldSet<Guid?>? Assignee { get; init; }

    public FieldSet<Guid?>? Sprint { get; init; }

    public FieldSet<int>? Priority { get; init; }

    public FieldSet<decimal?>? Points { get; init; }

    public FieldSet<Guid?>? Parent { get; init; }

    public FieldSet<IReadOnlyList<string>>? Tags { get; init; }

    // Feature only. Writing StatusLine (even unchanged) or setting ConfirmStatus stamps the status as verified now.
    public FieldSet<string>? Goal { get; init; }

    public FieldSet<string>? StatusLine { get; init; }

    // Feature only. The git branch its plan's agents push to; null or blank clears it.
    public FieldSet<string?>? SharedBranch { get; init; }

    // Feature only. The whole measure is written at once; null clears it.
    public FieldSet<FeatureMeasure?>? Measure { get; init; }

    public bool ConfirmStatus { get; init; }

    // Feature only. { "value": null } clears the health.
    public FieldSet<FeatureHealth?>? Health { get; init; }

    public IReadOnlyList<LinkValue> AddLinks { get; init; } = [];

    public IReadOnlyList<Guid> RemoveLinkIds { get; init; } = [];

    public FieldSet<long?>? EstimateTokens { get; init; }
}
