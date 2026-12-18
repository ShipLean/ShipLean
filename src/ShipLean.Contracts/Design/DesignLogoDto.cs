namespace ShipLean.Contracts.Design;

// DataUri is data:image/svg+xml;base64,… and null when the file is missing or too large.
public sealed record DesignLogoDto(string Key, string Path, string? DataUri);
