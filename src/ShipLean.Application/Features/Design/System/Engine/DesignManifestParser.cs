using System.Text.Json;
using ShipLean.Contracts.TaskChanges;

namespace ShipLean.Application.Features.Design;

// Reads design/design-system.json. Unknown keys are ignored; the first problem found is the one returned.
internal static class DesignManifestParser
{
    public static readonly IReadOnlyList<string> LogoKeys = ["mark", "mark-dark", "lockup-light", "lockup-dark", "mono", "favicon"];

    private static readonly string[] ScaleKeys = ["type", "space", "radius", "shadow"];

    private const string DefaultName = "Design system";

    public static DesignManifestResult Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? Read(document.RootElement)
                : Failed("isn’t a JSON object");
        }
        catch (JsonException exception)
        {
            return Failed($"has a JSON error on line {(exception.LineNumber ?? 0) + 1}");
        }
    }

    private static DesignManifestResult Failed(string problem) => new(null, problem);

    private static DesignManifestResult Read(JsonElement root)
    {
        var otherPaths = new List<string>();
        var name = DefaultName;
        var tier = 0;
        string? tokens = null;
        Dictionary<string, string> roles = [];
        Dictionary<string, IReadOnlyList<string>> scales = [];
        Dictionary<string, string> logo = [];
        Dictionary<string, IReadOnlyList<string>> screens = [];

        foreach (var property in root.EnumerateObject())
        {
            var problem = property.Name switch
            {
                "name" => String(property, v => name = v),
                "tier" => Tier(property, v => tier = v),
                "tokens" => String(property, v => tokens = v),
                "roles" => StringMap(property, roles),
                "scales" => StringListMap(property, scales, ScaleKeys),
                "logo" => StringMap(property, logo, LogoKeys),
                "screens" => StringListMap(property, screens, null),
                "components" => StringMap(property, null, paths: otherPaths),
                "app" => AppThemes(property, otherPaths),
                _ => null,
            };
            if (problem is not null)
            {
                return Failed(problem);
            }
        }

        var pathProblem = PathProblem(tokens, logo, screens, otherPaths);
        if (string.IsNullOrWhiteSpace(tokens))
        {
            return Failed("names no tokens file");
        }

        if (!tokens.EndsWith(".css", StringComparison.OrdinalIgnoreCase))
        {
            return Failed("has a tokens that isn’t a .css file");
        }

        var wrongLogo = logo.FirstOrDefault(l => !l.Value.EndsWith(".svg", StringComparison.OrdinalIgnoreCase));
        if (wrongLogo.Key is not null)
        {
            return Failed($"has a logo.{wrongLogo.Key} that isn’t a .svg file");
        }

        return pathProblem is not null
            ? Failed(pathProblem)
            : new DesignManifestResult(new DesignManifest(name, tier, tokens, roles, scales, logo, PlainFolders(screens), [.. otherPaths.Select(WithoutTrailingSlash)]), null);
    }

    private static string? PathProblem(string? tokens, Dictionary<string, string> logo, Dictionary<string, IReadOnlyList<string>> screens, List<string> otherPaths)
    {
        // Files must be plain as written; a folder or other path may carry one trailing slash.
        var files = new[] { tokens ?? string.Empty }.Where(t => t.Length > 0).Concat(logo.Values);
        var outside = files.FirstOrDefault(path => !RepoFilePath.IsPlain(path))
            ?? screens.Values.SelectMany(v => v).Concat(otherPaths).FirstOrDefault(path => !RepoFilePath.IsPlain(WithoutTrailingSlash(path)));
        return outside is null ? null : $"names a path outside the repository: {outside}";
    }

    // People write folders as "design/screens/"; the manifest holds the plain path. Only one slash goes, so "/", "//" and "a//" stay refused.
    private static string WithoutTrailingSlash(string path) => path.EndsWith('/') ? path[..^1] : path;

    private static Dictionary<string, IReadOnlyList<string>> PlainFolders(Dictionary<string, IReadOnlyList<string>> screens)
        => screens.ToDictionary(s => s.Key, s => (IReadOnlyList<string>)[.. s.Value.Select(WithoutTrailingSlash)]);

    private static string? String(JsonProperty property, Action<string> set)
    {
        if (property.Value.ValueKind != JsonValueKind.String)
        {
            return Wrong(property.Name, "a string");
        }

        set(property.Value.GetString() ?? string.Empty);
        return null;
    }

    private static string? Tier(JsonProperty property, Action<int> set)
    {
        if (property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetDouble(out var value))
        {
            return Wrong(property.Name, "a number");
        }

        set((int)Math.Clamp(Math.Floor(value), 0, 4));
        return null;
    }

    private static string? StringMap(JsonProperty property, Dictionary<string, string>? target, IReadOnlyList<string>? only = null, List<string>? paths = null)
    {
        if (property.Value.ValueKind != JsonValueKind.Object)
        {
            return Wrong(property.Name, "an object");
        }

        foreach (var entry in property.Value.EnumerateObject().Where(e => only is null || only.Contains(e.Name)))
        {
            if (entry.Value.ValueKind != JsonValueKind.String)
            {
                return Wrong($"{property.Name}.{entry.Name}", "a string");
            }

            var text = entry.Value.GetString() ?? string.Empty;
            if (target is not null)
            {
                target[entry.Name] = text;
            }

            paths?.Add(text);
        }

        return null;
    }

    private static string? StringListMap(JsonProperty property, Dictionary<string, IReadOnlyList<string>> target, IReadOnlyList<string>? only)
    {
        if (property.Value.ValueKind != JsonValueKind.Object)
        {
            return Wrong(property.Name, "an object");
        }

        foreach (var entry in property.Value.EnumerateObject().Where(e => only is null || only.Contains(e.Name)))
        {
            var key = $"{property.Name}.{entry.Name}";
            if (entry.Value.ValueKind != JsonValueKind.Array)
            {
                return Wrong(key, "a list");
            }

            var items = entry.Value.EnumerateArray().ToList();
            if (items.Any(item => item.ValueKind != JsonValueKind.String))
            {
                return Wrong(key, "a list of strings");
            }

            target[entry.Name] = items.Select(item => item.GetString() ?? string.Empty).ToList();
        }

        return null;
    }

    private static string? AppThemes(JsonProperty property, List<string> paths)
    {
        if (property.Value.ValueKind != JsonValueKind.Object)
        {
            return Wrong(property.Name, "an object");
        }

        foreach (var surface in property.Value.EnumerateObject())
        {
            if (surface.Value.ValueKind != JsonValueKind.Object)
            {
                return Wrong($"app.{surface.Name}", "an object");
            }

            if (!surface.Value.TryGetProperty("theme", out var theme))
            {
                continue;
            }

            if (theme.ValueKind != JsonValueKind.String)
            {
                return Wrong($"app.{surface.Name}.theme", "a string");
            }

            paths.Add(theme.GetString() ?? string.Empty);
        }

        return null;
    }

    private static string Wrong(string key, string kind) => $"has a {key} that isn’t {kind}";
}
