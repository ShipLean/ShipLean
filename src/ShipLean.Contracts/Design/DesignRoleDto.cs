namespace ShipLean.Contracts.Design;

// IsBackground: drawn as a plain swatch. Otherwise "Aa" in the value on OnLight/OnDark. Contrast is the lowest over the surfaces it is checked on; null when not checked or not computable.
public sealed record DesignRoleDto(
    string Role, string Description, bool Optional, string Token, string? Light, string? Dark, bool IsBackground, string? OnLight, string? OnDark,
    decimal? ContrastLight, decimal? ContrastDark, decimal? Needs, bool? Passes);
