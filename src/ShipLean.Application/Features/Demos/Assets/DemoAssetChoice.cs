using ShipLean.Contracts.Demos.Assets;

namespace ShipLean.Application.Features.Demos.Assets;

// The assets a sprint demo prompt lists, in the order they are numbered (the first is asset-1). NotListed counts those that did not fit.
public sealed record DemoAssetChoice(IReadOnlyList<DemoAssetFile> Files, int NotListed);
