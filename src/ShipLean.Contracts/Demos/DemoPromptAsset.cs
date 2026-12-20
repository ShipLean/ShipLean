using ShipLean.Contracts.Demos.Assets;

namespace ShipLean.Contracts.Demos;

// One asset as the sprint demo prompt lists it. LocalName is the file name in the agent's shell (DemoAssetLinks.LocalName); Url is its download link.
public sealed record DemoPromptAsset(string Name, DemoAssetKind Kind, string? WhenToUse, string? Source, string LocalName, string Url);
