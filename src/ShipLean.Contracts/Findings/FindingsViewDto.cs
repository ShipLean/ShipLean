namespace ShipLean.Contracts.Findings;

// GET /api/projects/{projectId}/findings (K6). Labels are written on the server; Agents is null with no mcp event.
public sealed record FindingsViewDto(
    string AppName,
    string PeriodLabel,
    string InstallationsLabel,
    string? ActivePeopleLabel,
    string? Installation,
    bool Empty,
    IReadOnlyList<FindingsViewInstallationDto> Installations,
    IReadOnlyList<FindingsViewNameDto> Names,
    string? NamesNote,
    FindingsViewAgentsDto? Agents);
