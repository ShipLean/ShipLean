using static ShipLean.Application.Features.Design.DesignSay;

namespace ShipLean.Application.Features.Design;

// DS1: checks 1.1 to 1.9.
internal static class DesignTokenChecks
{
    private const string AgentFileTopic = "design/README.md";

    public static IEnumerable<DesignCheckResult> Run(DesignReadContext ctx)
    {
        yield return Manifest(ctx);
        yield return FrontDoor(ctx);
        yield return PlainCss(ctx);
        yield return BothThemes(ctx);
        yield return RolesCovered(ctx);
        yield return ScalesCovered(ctx);
        yield return ValuesCanBeRead(ctx);
        yield return Contrast(ctx);
        yield return AgentPointer(ctx);
    }

    private static DesignCheckResult Manifest(DesignReadContext ctx)
    {
        var named = new[] { ctx.Manifest.Tokens }.Concat(ctx.Manifest.Logo.Values).Concat(ctx.ScreenFolders).Concat(ctx.Manifest.OtherPaths).Distinct().ToList();
        var missing = named.Where(path => !ctx.Exists(path)).ToList();
        if (missing.Count == 0)
        {
            return Pass("1.1", $"{DesignRules.ManifestPath} parses, and the {Plural(named.Count, "path", "paths")} it names exist");
        }

        return ctx.Truncated
            ? NotReported("1.1", $"The file list is cut short, so ShipLean can’t tell whether {List(missing)} exist")
            : Fail("1.1", $"{Num(missing.Count)} of {Plural(named.Count, "path", "paths")} named in the manifest don’t exist: {List(missing)}");
    }

    private static DesignCheckResult FrontDoor(DesignReadContext ctx)
    {
        var path = DesignRules.ReadmePath;
        if (!ctx.HasFile(path))
        {
            return ctx.Truncated ? NotReported("1.2", $"The file list is cut short, so ShipLean can’t tell whether {path} exists") : Fail("1.2", $"{path} doesn’t exist");
        }

        var text = ctx.Text(path);
        if (text is null)
        {
            return NotReported("1.2", $"{path} wasn’t read");
        }

        var name = ctx.Manifest.Tokens[(ctx.Manifest.Tokens.LastIndexOf('/') + 1)..];
        return text.Contains(ctx.Manifest.Tokens, StringComparison.Ordinal) || text.Contains(name, StringComparison.Ordinal)
            ? Pass("1.2", $"{path} names {ctx.Manifest.Tokens}")
            : Fail("1.2", $"{path} doesn’t link or name {ctx.Manifest.Tokens}");
    }

    // Checks 1.3 to 1.8 need the tokens file: when it isn't there, they say why.
    private static DesignCheckResult? NoTokens(DesignReadContext ctx, string id)
    {
        if (ctx.Tokens is not null)
        {
            return null;
        }

        var path = ctx.Manifest.Tokens;
        if (ctx.HasFile(path))
        {
            return NotReported(id, $"{path} wasn’t read");
        }

        return ctx.Truncated ? NotReported(id, $"The file list is cut short, so ShipLean can’t tell whether {path} exists") : Fail(id, $"{path} doesn’t exist");
    }

    private static DesignCheckResult PlainCss(DesignReadContext ctx)
    {
        if (NoTokens(ctx, "1.3") is { } none)
        {
            return none;
        }

        var tokens = ctx.Tokens!;
        var problems = new List<string>();
        AddIf(problems, tokens.UsesTheme, "uses @theme");
        AddIf(problems, tokens.UsesTailwind, "uses @tailwind");
        AddIf(problems, tokens.UsesApply, "uses @apply");
        AddIf(problems, tokens.UsesPreprocessorVariable, "uses a preprocessor variable");
        AddIf(problems, !tokens.HasRootProperties, "has no custom property on :root");
        return problems.Count == 0
            ? Pass("1.3", $"{ctx.Manifest.Tokens}: custom properties on :root, no build step")
            : Fail("1.3", $"{ctx.Manifest.Tokens} {string.Join(" and ", problems)}");
    }

    private static DesignCheckResult BothThemes(DesignReadContext ctx)
    {
        if (NoTokens(ctx, "1.4") is { } none)
        {
            return none;
        }

        var tokens = ctx.Tokens!;
        var media = tokens.DarkMediaNames.ToHashSet();
        var forced = tokens.DarkForcedNames.ToHashSet();
        var problems = new List<string>();
        AddIf(problems, !tokens.HasDarkMedia, "has no dark colours under prefers-color-scheme");
        AddIf(problems, tokens.HasDarkMedia && !tokens.DarkMediaGuarded, "has dark colours under prefers-color-scheme without :not([data-theme=\"light\"])");
        AddIf(problems, forced.Count == 0, "has no [data-theme=\"dark\"] rule");
        if (media.Count > 0 && forced.Count > 0 && !media.SetEquals(forced))
        {
            var differ = media.Except(forced).Concat(forced.Except(media)).Order(StringComparer.Ordinal);
            problems.Add($"has different names under the media query and [data-theme=\"dark\"]: {List(differ)}");
        }

        return problems.Count == 0
            ? Pass("1.4", $"{ctx.Manifest.Tokens}: dark under prefers-color-scheme and [data-theme=\"dark\"], {Plural(media.Count, "token", "tokens")} each")
            : Fail("1.4", $"{ctx.Manifest.Tokens} {string.Join(" and ", problems)}");
    }

    private static DesignCheckResult RolesCovered(DesignReadContext ctx)
    {
        var missing = DesignRoleSpecs.Required.Where(role => !ctx.IsMapped(role)).ToList();
        var optional = DesignRoleSpecs.Optional.Count(ctx.IsMapped);
        var total = DesignRoleSpecs.Required.Count;
        var accentGap = ctx.IsMapped("accent") && !ctx.IsMapped("accent-foreground");
        if (missing.Count == 0 && !accentGap)
        {
            return Pass("1.5", $"{Num(total)} of {Num(total)} required roles, and {Plural(optional, "optional one", "optional ones")}");
        }

        var parts = new List<string>();
        AddIf(parts, missing.Count > 0, $"{Num(total - missing.Count)} of {Num(total)} required roles; missing {List(missing, 6)}");
        AddIf(parts, accentGap, "accent needs accent-foreground");
        return Fail("1.5", string.Join("; ", parts));
    }

    private static DesignCheckResult ScalesCovered(DesignReadContext ctx)
    {
        int Count(string key) => ctx.Manifest.Scales.TryGetValue(key, out var list) ? list.Count : 0;
        var problems = new List<string>();
        AddIf(problems, Count("type") < 4, $"{Num(Count("type"))} type tokens, needs 4");
        AddIf(problems, Count("space") < 4, $"{Num(Count("space"))} space tokens, needs 4");
        AddIf(problems, Count("radius") < 1, "no radius token");
        AddIf(problems, !ctx.Manifest.Scales.ContainsKey("shadow"), "no shadow list");
        return problems.Count == 0
            ? Pass("1.6", $"{Num(Count("type"))} type, {Num(Count("space"))} space, {Num(Count("radius"))} radius, {Num(Count("shadow"))} shadow")
            : Fail("1.6", $"The manifest has {string.Join(", ", problems)}");
    }

    private static DesignCheckResult ValuesCanBeRead(DesignReadContext ctx)
    {
        if (NoTokens(ctx, "1.7") is { } none)
        {
            return none;
        }

        var problems = new List<string>();
        var checkedTokens = 0;
        foreach (var token in ctx.Manifest.Roles.Values.Distinct())
        {
            checkedTokens++;
            problems.AddRange(TokenProblems(ctx, token, false));
        }

        foreach (var (kind, list) in ctx.Manifest.Scales)
        {
            foreach (var token in list)
            {
                checkedTokens++;
                problems.AddRange(TokenProblems(ctx, token, kind is "type" or "space" or "radius"));
            }
        }

        return problems.Count == 0
            ? Pass("1.7", $"{Plural(checkedTokens, "token", "tokens")} resolve to a literal in light and dark")
            : Fail("1.7", $"{List(problems)}");
    }

    private static IEnumerable<string> TokenProblems(DesignReadContext ctx, string token, bool inPx)
    {
        var tokens = ctx.Tokens!;
        if (!tokens.Has(token))
        {
            yield return $"{token} isn’t in {ctx.Manifest.Tokens}";
            yield break;
        }

        foreach (var (theme, dark) in new[] { ("light", false), ("dark", true) })
        {
            var value = tokens.Resolve(token, dark);
            if (!CssTokens.IsLiteral(value))
            {
                yield return $"{token} isn’t a literal in {theme}";
            }
            else if (inPx && DesignSizes.Px(value) is null)
            {
                yield return $"{token} is {value} in {theme}, not px";
            }
        }
    }

    private static DesignCheckResult Contrast(DesignReadContext ctx)
    {
        if (NoTokens(ctx, "1.8") is { } none)
        {
            return none;
        }

        var failures = new List<string>();
        var tooLight = new List<string>();
        var computed = 0;
        var notComputed = 0;
        foreach (var (role, surface, needs) in DesignContrastPairs.For(ctx))
        {
            foreach (var (theme, dark) in new[] { ("light", false), ("dark", true) })
            {
                var ratio = ctx.Contrast(role, surface, dark);
                if (ratio is null)
                {
                    notComputed++;
                    continue;
                }

                computed++;
                if (ratio < needs)
                {
                    failures.Add($"{role} on {surface} is {Num(ratio.Value)}:1 in {theme}, needs {Num(needs)}");
                }
                else if (needs < 4.5m && ratio < 4.5m && !tooLight.Contains(role))
                {
                    tooLight.Add(role);
                }
            }
        }

        if (failures.Count > 0)
        {
            return Fail("1.8", List(failures));
        }

        if (notComputed > 0 || computed == 0)
        {
            return NotReported("1.8", $"{Plural(notComputed, "pair", "pairs")} can’t be computed: ShipLean reads hex, rgb() and hsl() colours only");
        }

        var tail = tooLight.Count > 0 ? $". Too light for text: {List(tooLight)}" : string.Empty;
        return Pass("1.8", $"All {Plural(computed, "pair", "pairs")} pass, in light and dark{tail}");
    }

    private static DesignCheckResult AgentPointer(DesignReadContext ctx)
    {
        string[] names = ["AGENTS.md", "CLAUDE.md"];
        var present = names.Where(ctx.HasFile).ToList();
        if (present.Count == 0)
        {
            return ctx.Truncated
                ? NotReported("1.9", "The file list is cut short, so ShipLean can’t tell whether AGENTS.md exists")
                : Fail("1.9", "The repository has no AGENTS.md or CLAUDE.md");
        }

        var texts = present.Select(name => (Name: name, Text: ctx.Text(name))).ToList();
        var named = texts.FirstOrDefault(t => t.Text?.Contains(AgentFileTopic, StringComparison.Ordinal) == true);
        if (named.Name is not null)
        {
            return Pass("1.9", $"{named.Name} points UI work at {AgentFileTopic}");
        }

        return texts.Any(t => t.Text is null)
            ? NotReported("1.9", $"{List(present)} wasn’t read")
            : Fail("1.9", $"{List(present)} doesn’t name {AgentFileTopic}");
    }

    private static void AddIf(List<string> list, bool condition, string text)
    {
        if (condition)
        {
            list.Add(text);
        }
    }
}
