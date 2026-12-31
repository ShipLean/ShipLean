using ShipLean.Application.Features.Demos.Assets;
using ShipLean.Contracts.Demos;

namespace ShipLean.Application.Features.Demos.Runs;

// The brand's blob work and the chosen assets, read before any transaction.
public sealed record DemoRunInputs(DemoBrandInspection Inspection, DemoAssetChoice Assets);
