namespace ShipLean.Application.Features.Design;

// The path of a picture's other theme: the last whole word "light" or "dark" swapped for the other, in the same letter case.
internal static class DesignThemePair
{
    public static string? Partner(string path)
    {
        for (var end = path.Length; end >= 4; end--)
        {
            var start = end - 5;
            var darkStart = end - 4;
            if (Word(path, start, end, "light") is { } light)
            {
                return path[..start] + Match(light, "dark") + path[end..];
            }

            if (Word(path, darkStart, end, "dark") is { } dark)
            {
                return path[..darkStart] + Match(dark, "light") + path[end..];
            }
        }

        return null;
    }

    private static string? Word(string path, int start, int end, string word)
    {
        if (start < 0 || !string.Equals(path[start..end], word, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var before = start == 0 || !char.IsLetter(path[start - 1]);
        var after = end == path.Length || !char.IsLetter(path[end]);
        return before && after ? path[start..end] : null;
    }

    private static string Match(string original, string replacement)
    {
        if (original.All(char.IsUpper))
        {
            return replacement.ToUpperInvariant();
        }

        return char.IsUpper(original[0]) ? char.ToUpperInvariant(replacement[0]) + replacement[1..] : replacement;
    }
}
