using ShipLean.Contracts.Persisted;

namespace ShipLean.Application.Criteria;

// What saved criteria mean while a project's sprints are off: the sprint clauses are kept and not applied, so an "all"
// group behaves as if they were absent and an "any" group drops them.
public static class SprintClauses
{
    // The criteria to apply. No clauses left means a filter matches everything.
    public static CriteriaJson Applied(CriteriaJson criteria, bool sprintsOn)
        => sprintsOn ? criteria : criteria with { Clauses = [.. criteria.Clauses.Where(c => c.Field != FieldIds.Sprint)] };

    // A card style or swimlane rule with nothing left matches nothing, not everything, so its caller skips it.
    public static bool RuleIsOff(CriteriaJson criteria, bool sprintsOn)
        => !sprintsOn && criteria.Clauses.Count > 0 && criteria.Clauses.All(c => c.Field == FieldIds.Sprint);
}
