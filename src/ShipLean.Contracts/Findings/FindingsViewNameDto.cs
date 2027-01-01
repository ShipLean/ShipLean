namespace ShipLean.Contracts.Findings;

// One row of the page's names: a name and its source, "web" or "mcp".
public sealed record FindingsViewNameDto(
    string Name,
    string Source,
    string SourceLabel,
    string PeopleLabel,
    string? PeopleLongLabel,
    string UsesLabel,
    string UsesBeforeLabel,
    string ChangeLabel);
