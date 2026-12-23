using ShipLean.Contracts.Retros.Decide;

namespace ShipLean.Contracts.Retros;

// A new action item in ProjectId over points of PointsProjectId.
public sealed record RetroActionDraft(Guid ProjectId, Guid PointsProjectId, RetroActionNew Action, RetroActionBody? Body);
