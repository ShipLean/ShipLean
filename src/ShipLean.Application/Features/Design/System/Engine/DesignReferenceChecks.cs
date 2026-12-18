using static ShipLean.Application.Features.Design.DesignSay;

namespace ShipLean.Application.Features.Design;

// DS2: checks 2.1 to 2.4.
internal static class DesignReferenceChecks
{
    public static IEnumerable<DesignCheckResult> Run(DesignReadContext ctx)
    {
        yield return Logo(ctx);
        yield return Screens(ctx);
        yield return BothThemes(ctx);
        yield return MainScreens(ctx);
    }

    private static DesignCheckResult Logo(DesignReadContext ctx)
    {
        var problems = new List<string>();
        var absent = new List<string>();
        var unread = new List<string>();
        foreach (var key in DesignManifestParser.LogoKeys)
        {
            if (!ctx.Manifest.Logo.TryGetValue(key, out var path))
            {
                problems.Add($"no {key} logo in the manifest");
            }
            else if (!ctx.HasFile(path))
            {
                absent.Add($"{path} ({key})");
            }
            else if (key.StartsWith("lockup", StringComparison.Ordinal))
            {
                var text = ctx.Text(path);
                if (text is null)
                {
                    unread.Add(path);
                }
                else if (text.Contains("<text", StringComparison.OrdinalIgnoreCase))
                {
                    problems.Add($"{path} holds live text: outline it so no font is needed");
                }
            }
        }

        if (!ctx.Truncated)
        {
            problems.AddRange(absent.Select(a => $"{a} doesn’t exist"));
        }

        if (problems.Count > 0)
        {
            return Fail("2.1", string.Join("; ", problems));
        }

        if (absent.Count > 0)
        {
            return NotReported("2.1", $"The file list is cut short, so ShipLean can’t tell whether {List(absent)} exist");
        }

        return unread.Count > 0
            ? NotReported("2.1", $"{List(unread)} wasn’t read, so ShipLean can’t tell whether it holds live text")
            : Pass("2.1", "Mark and lockup in light and dark, a mono mark and a favicon; no live text in the lockups");
    }

    private static DesignCheckResult Screens(DesignReadContext ctx)
    {
        var folders = ctx.ScreenFolders.ToList();
        if (folders.Count == 0)
        {
            return Fail("2.2", "The manifest names no screenshot folder");
        }

        var missing = folders.Where(f => !ctx.HasFolder(f)).ToList();
        var empty = folders.Except(missing).Where(f => !ctx.Pictures(f).Any()).ToList();
        if (missing.Count == 0 && empty.Count == 0)
        {
            var pictures = folders.Sum(f => ctx.Pictures(f).Count());
            return Pass("2.2", $"{Plural(folders.Count, "screenshot folder", "screenshot folders")} with {Plural(pictures, "picture", "pictures")}");
        }

        if (ctx.Truncated)
        {
            return NotReported("2.2", $"The file list is cut short, so ShipLean can’t tell what {List(missing.Concat(empty))} holds");
        }

        var parts = new List<string>();
        if (missing.Count > 0)
        {
            parts.Add($"{List(missing)} doesn’t exist");
        }

        if (empty.Count > 0)
        {
            parts.Add($"{List(empty)} holds no picture");
        }

        return Fail("2.2", string.Join("; ", parts));
    }

    private static DesignCheckResult BothThemes(DesignReadContext ctx)
    {
        var pictures = ctx.ScreenFolders.SelectMany(ctx.Pictures).Distinct().ToList();
        if (pictures.Count == 0)
        {
            return NotReported("2.3", "There are no screenshots to pair");
        }

        var unpaired = pictures.Where(p => DesignThemePair.Partner(p) is not { } partner || !ctx.HasFile(partner)).ToList();
        if (unpaired.Count == 0)
        {
            return Pass("2.3", $"All {Plural(pictures.Count, "picture", "pictures")} have a light and a dark one");
        }

        return ctx.Truncated
            ? NotReported("2.3", $"The file list is cut short, so ShipLean can’t tell whether {List(unpaired)} have a pair")
            : Fail("2.3", $"{Num(unpaired.Count)} of {Plural(pictures.Count, "picture", "pictures")} have no light or dark pair: {List(unpaired)}");
    }

    private static DesignCheckResult MainScreens(DesignReadContext ctx)
        => DesignClaims.Claim("2.4", 2, ctx.Manifest.Tier, "The manifest claims these folders cover the main screens. ShipLean can’t check that");
}
