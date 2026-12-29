using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Contracts.Retros;

public sealed record RetroActionRowDto(RetroActionRefDto Action, RetroThemeRefDto? Theme, SprintRef? RaisedIn, UserRef? Owner, RetroVerdict? Impact,
    TokenEstimateDto? Tokens = null);
