namespace ShipLean.Contracts.Rituals;

// GET api/projects/{projectId}/rituals. CanManage: the viewer is a project admin. ConnectionMissing: the project has no live agent connection.
public sealed record RitualListDto(bool CanManage, string ZoneLabel, bool ConnectionMissing, IReadOnlyList<RitualListItemDto> Rituals);
