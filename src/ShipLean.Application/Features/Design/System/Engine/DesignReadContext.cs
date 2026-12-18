namespace ShipLean.Application.Features.Design;

// What the checks read: the manifest, the commit's files and the parsed tokens file (null when it isn't there to read).
internal sealed class DesignReadContext
{
    private static readonly string[] PictureExtensions = [".png", ".jpg", ".jpeg", ".webp", ".gif"];

    public DesignReadContext(DesignManifest manifest, DesignFiles files)
    {
        Manifest = manifest;
        Files = files;
        Tokens = files.Texts.TryGetValue(manifest.Tokens, out var css) ? CssTokens.Read(css) : null;
    }

    public DesignManifest Manifest { get; }

    public DesignFiles Files { get; }

    public CssTokens? Tokens { get; }

    public bool Truncated => Files.Truncated;

    public bool HasFile(string path) => Files.Paths.Contains(path);

    public bool HasFolder(string folder) => Files.Paths.Any(p => p.StartsWith(folder + "/", StringComparison.Ordinal));

    public bool Exists(string path) => HasFile(path) || HasFolder(path);

    public string? Text(string path) => Files.Texts.GetValueOrDefault(path);

    public IEnumerable<string> Pictures(string folder)
        => Files.Paths.Where(p => p.StartsWith(folder + "/", StringComparison.Ordinal) && PictureExtensions.Any(e => p.EndsWith(e, StringComparison.OrdinalIgnoreCase)))
            .Order(StringComparer.Ordinal);

    public IEnumerable<string> ScreenFolders => Manifest.Screens.Values.SelectMany(v => v).Distinct();

    public bool IsMapped(string role) => Manifest.Roles.ContainsKey(role);

    public string? TokenOf(string role) => Manifest.Roles.GetValueOrDefault(role);

    // The role's token resolved in one theme; null when the role isn't mapped or the token doesn't resolve.
    public string? Value(string role, bool dark)
    {
        var token = TokenOf(role);
        return token is null ? null : Tokens?.Resolve(token, dark);
    }

    public decimal? Contrast(string role, string surface, bool dark)
    {
        var front = DesignColor.Parse(Value(role, dark));
        var back = DesignColor.Parse(Value(surface, dark));
        return front is null || back is null ? null : DesignColor.Contrast(front.Value, back.Value);
    }
}
