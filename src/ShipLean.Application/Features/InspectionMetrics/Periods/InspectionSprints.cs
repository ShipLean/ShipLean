using ShipLean.Contracts.Views.InspectionMetrics;

namespace ShipLean.Application.Features.InspectionMetrics.Periods;

// The project and its periods, oldest first: its live sprints, or its weeks while sprints are off. What the service passes to the
// window and the aggregator (periods are not facts).
public sealed record InspectionSprints(
    InspectionProjectDto Project, IReadOnlyList<InspectionSprint> Sprints, InspectionCadence Cadence = InspectionCadence.Sprints);
