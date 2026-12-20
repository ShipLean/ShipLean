namespace ShipLean.Contracts.Rituals;

// GET api/projects/{projectId}/rituals/form. Ritual is null for a new one; DefaultConnectionName is null when the project has no connection.
public sealed record RitualFormDto(string ZoneLabel, string? DefaultConnectionName, IReadOnlyList<RitualConnectionOptionDto> Connections, RitualFormValuesDto? Ritual);
