namespace ShipLean.Application.Features.Design;

// Problem is a sentence fragment that follows the file name: "has a JSON error on line 18", "names no tokens file".
public sealed record DesignManifestResult(DesignManifest? Manifest, string? Problem);
