namespace ShipLean.Application.Features.Design;

// The custom properties of a tokens file, per theme. Light is :root (and [data-theme="light"] over it, and @theme); dark is the dark media query and
// [data-theme="dark"] over light. A theme's value is the dark one over the light one.
internal sealed class CssTokens
{
    private const int MaxDepth = 16;
    private const string GuardLight = ":not([data-theme=light])";
    private const string GuardDark = ":not([data-theme=dark])";

    private static readonly string[] NonLiteralFunctions = ["var", "calc", "color-mix", "env", "min", "max", "clamp", "attr"];

    private readonly Dictionary<string, string> _light = [];
    private readonly Dictionary<string, string> _lightOverride = [];
    private readonly Dictionary<string, string> _darkMedia = [];
    private readonly Dictionary<string, string> _darkForced = [];

    private CssTokens()
    {
    }

    public bool HasRootProperties { get; private set; }

    public bool UsesTheme { get; private set; }

    public bool UsesTailwind { get; private set; }

    public bool UsesApply { get; private set; }

    public bool UsesPreprocessorVariable { get; private set; }

    public bool HasDarkMedia { get; private set; }

    // True when every dark rule under the media query has :not([data-theme="light"]) on its selector.
    public bool DarkMediaGuarded { get; private set; } = true;

    public IReadOnlyCollection<string> DarkMediaNames => _darkMedia.Keys;

    public IReadOnlyCollection<string> DarkForcedNames => _darkForced.Keys;

    public IEnumerable<string> AllNames => _light.Keys.Concat(_lightOverride.Keys).Concat(_darkMedia.Keys).Concat(_darkForced.Keys).Distinct();

    public static CssTokens Read(string css)
    {
        var tokens = new CssTokens();
        var block = CssParser.Parse(css);
        tokens.Flag(block);
        tokens.Collect(block.Rules, false);
        return tokens;
    }

    public bool Has(string name) => AllNames.Contains(name);

    // The value with every var() replaced from the same theme; null when a var() can't be resolved.
    public string? Resolve(string name, bool dark) => Resolve(name, dark, 0, []);

    // True when the resolved value holds no function that depends on something else.
    public static bool IsLiteral(string? value)
        => !string.IsNullOrWhiteSpace(value) && !FunctionNames(value).Any(f => NonLiteralFunctions.Contains(f));

    private static IEnumerable<string> FunctionNames(string value)
    {
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] != '(')
            {
                continue;
            }

            var start = i;
            while (start > 0 && (char.IsLetterOrDigit(value[start - 1]) || value[start - 1] == '-'))
            {
                start--;
            }

            yield return value[start..i].ToLowerInvariant();
        }
    }

    private string? Lookup(string name, bool dark)
    {
        if (dark)
        {
            if (_darkForced.TryGetValue(name, out var forced))
            {
                return forced;
            }

            if (_darkMedia.TryGetValue(name, out var media))
            {
                return media;
            }
        }

        if (_lightOverride.TryGetValue(name, out var overridden))
        {
            return overridden;
        }

        return _light.GetValueOrDefault(name);
    }

    private string? Resolve(string name, bool dark, int depth, HashSet<string> visiting)
    {
        var raw = Lookup(name, dark);
        if (raw is null || depth > MaxDepth || !visiting.Add(name))
        {
            return null;
        }

        var resolved = Substitute(raw, dark, depth + 1, visiting);
        visiting.Remove(name);
        return resolved?.Trim();
    }

    private string? Substitute(string value, bool dark, int depth, HashSet<string> visiting)
    {
        var at = value.IndexOf("var(", StringComparison.OrdinalIgnoreCase);
        if (at < 0)
        {
            return value;
        }

        var close = MatchingParen(value, at + 3);
        if (close < 0)
        {
            return null;
        }

        var inner = value[(at + 4)..close];
        var comma = FirstTopLevelComma(inner);
        var reference = (comma < 0 ? inner : inner[..comma]).Trim();
        var fallback = comma < 0 ? null : inner[(comma + 1)..].Trim();
        var replacement = Resolve(reference, dark, depth, visiting);
        if (replacement is null && fallback is not null)
        {
            replacement = Substitute(fallback, dark, depth, visiting);
        }

        var rest = replacement is null ? null : Substitute(value[(close + 1)..], dark, depth, visiting);
        return rest is null ? null : value[..at] + replacement + rest;
    }

    private static int MatchingParen(string value, int open)
    {
        var depth = 0;
        for (var i = open; i < value.Length; i++)
        {
            if (value[i] == '(')
            {
                depth++;
            }
            else if (value[i] == ')' && --depth == 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static int FirstTopLevelComma(string text)
    {
        var depth = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '(')
            {
                depth++;
            }
            else if (text[i] == ')')
            {
                depth--;
            }
            else if (text[i] == ',' && depth == 0)
            {
                return i;
            }
        }

        return -1;
    }

    // At-rules and preprocessor variables anywhere in the file.
    private void Flag(CssBlock block)
    {
        UsesPreprocessorVariable |= block.Declarations.Any(d => d.Name.StartsWith('$') || d.Name.StartsWith('@'));

        foreach (var rule in block.Rules)
        {
            var name = AtRuleName(rule.Prelude);
            UsesTheme |= name == "@theme";
            UsesTailwind |= name == "@tailwind";
            UsesApply |= name == "@apply";
            Flag(new CssBlock(rule.Declarations, rule.Rules));
        }
    }

    private static string AtRuleName(string prelude)
    {
        if (!prelude.StartsWith('@'))
        {
            return string.Empty;
        }

        var end = prelude.IndexOfAny([' ', '\t', '\r', '\n', '(', '{']);
        return (end < 0 ? prelude : prelude[..end]).ToLowerInvariant();
    }

    private void Collect(IReadOnlyList<CssRule> rules, bool inDarkMedia)
    {
        foreach (var rule in rules.Where(r => r.HasBlock))
        {
            var name = AtRuleName(rule.Prelude);
            if (name == "@theme")
            {
                AddProperties(_light, rule.Declarations);
            }
            else if (name.Length > 0)
            {
                var dark = inDarkMedia || (name == "@media" && Compact(rule.Prelude).Contains("prefers-color-scheme:dark", StringComparison.Ordinal));
                Collect(rule.Rules, dark);
            }
            else
            {
                CollectSelectors(rule, inDarkMedia);
            }
        }
    }

    private void CollectSelectors(CssRule rule, bool inDarkMedia)
    {
        foreach (var selector in SplitSelectors(rule.Prelude))
        {
            var guarded = selector.Contains(GuardLight, StringComparison.Ordinal);
            var bare = selector.Replace(GuardLight, string.Empty, StringComparison.Ordinal).Replace(GuardDark, string.Empty, StringComparison.Ordinal);
            if (bare.Contains("[data-theme=dark]", StringComparison.Ordinal))
            {
                AddProperties(_darkForced, rule.Declarations);
            }
            else if (bare.Contains("[data-theme=light]", StringComparison.Ordinal))
            {
                AddProperties(_lightOverride, rule.Declarations);
            }
            else if (bare is ":root" or "html")
            {
                AddRoot(rule.Declarations, inDarkMedia, guarded);
            }
        }
    }

    private void AddRoot(IReadOnlyList<CssDeclaration> declarations, bool inDarkMedia, bool guarded)
    {
        var any = declarations.Any(d => d.Name.StartsWith("--", StringComparison.Ordinal));
        if (!inDarkMedia)
        {
            AddProperties(_light, declarations);
            HasRootProperties |= any;
            return;
        }

        HasDarkMedia |= any;
        DarkMediaGuarded &= guarded || !any;
        AddProperties(_darkMedia, declarations);
    }

    private static void AddProperties(Dictionary<string, string> target, IReadOnlyList<CssDeclaration> declarations)
    {
        foreach (var declaration in declarations.Where(d => d.Name.StartsWith("--", StringComparison.Ordinal)))
        {
            target[declaration.Name] = declaration.Value;
        }
    }

    // Selectors with their whitespace and quotes removed, split at the commas outside brackets.
    private static IEnumerable<string> SplitSelectors(string prelude)
    {
        var depth = 0;
        var current = new System.Text.StringBuilder();
        foreach (var c in prelude)
        {
            if (c is '(' or '[')
            {
                depth++;
            }
            else if (c is ')' or ']')
            {
                depth--;
            }

            if (c == ',' && depth == 0)
            {
                yield return Compact(current.ToString());
                current.Clear();
                continue;
            }

            current.Append(c);
        }

        yield return Compact(current.ToString());
    }

    private static string Compact(string text)
        => new(text.Where(c => !char.IsWhiteSpace(c) && c is not ('"' or '\'')).Select(char.ToLowerInvariant).ToArray());
}
