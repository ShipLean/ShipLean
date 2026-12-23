using ShipLean.Contracts.Refs;

namespace ShipLean.Contracts.Retros;

public sealed record RetroActionDetailDto(
    RetroActionRefDto Action,
    RetroThemeRefDto? Theme,
    IReadOnlyList<RetroPointDto> Points,
    SprintRef? RaisedIn,
    IReadOnlyDictionary<Guid, string> PointProjects, // point id to project key, only for points of another project than the item's
    int HiddenPoints); // points in projects the viewer is not in; they are not in Points
