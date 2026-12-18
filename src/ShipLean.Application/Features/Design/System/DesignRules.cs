namespace ShipLean.Application.Features.Design;

public static class DesignRules
{
    // Bump when a rule changes, so stored readings are made again.
    public const int Version = 1;

    public const string ManifestPath = "design/design-system.json";

    public const string ReadmePath = "design/README.md";

    // The standard is a fixed document, not a setting.
#pragma warning disable S1075
    public const string StandardUrl = "https://github.com/ShipLean/ShipLean/blob/main/docs/design-system.md";
#pragma warning restore S1075

    public const int MaxTextBytes = 512 * 1024;

    public const int MaxLogoBytes = 100 * 1024;

    public static readonly TimeSpan ReadEvery = TimeSpan.FromMinutes(10);
}
