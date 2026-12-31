namespace ShipLean.Application.Features.InspectionMetrics.Periods;

// One period of the view, by its first and last day: a live sprint of the project, or a week (InspectionWeeks) while sprints are
// off. Its id is the period id on the wire. Short is the short name when it isn't made from the name.
public sealed record InspectionSprint(Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, string? Short = null)
{
    // "Sprint 23" reads "S23"; any other sprint name stays as it is.
    public string ShortName => Short ?? (Name.StartsWith("Sprint ", StringComparison.Ordinal) ? $"S{Name["Sprint ".Length..]}" : Name);
}
