using System.Text.RegularExpressions;

namespace ShipLean.Contracts.Design;

// Pairs light and dark pictures into screens. The theme word is the last "light" or "dark" segment of the name before the extension, between
// '.', '-' or '_' delimiters (case-insensitive); two pictures pair when their names are equal apart from that word.
public static partial class MockupScreens
{
    public static IReadOnlyList<MockupScreenDto> Pair(IEnumerable<MockupPictureDto> pictures)
    {
        var screens = new List<MockupScreenDto>();
        var groups = new Dictionary<string, (List<MockupPictureDto> Light, List<MockupPictureDto> Dark)>(StringComparer.OrdinalIgnoreCase);
        foreach (var picture in pictures)
        {
            var theme = ThemeOf(picture.Name);
            if (theme is null)
            {
                screens.Add(new MockupScreenDto(picture.Name, picture, null));
                continue;
            }

            if (!groups.TryGetValue(theme.Value.Key, out var group))
            {
                group = ([], []);
                groups[theme.Value.Key] = group;
            }

            (theme.Value.IsDark ? group.Dark : group.Light).Add(picture);
        }

        foreach (var (light, dark) in groups.Values)
        {
            AddScreens(screens, light.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList(), dark.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList());
        }

        return screens.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static void AddScreens(List<MockupScreenDto> screens, List<MockupPictureDto> lights, List<MockupPictureDto> darks)
    {
        for (var i = 0; i < Math.Max(lights.Count, darks.Count); i++)
        {
            if (i < lights.Count)
            {
                screens.Add(new MockupScreenDto(lights[i].Name, lights[i], i < darks.Count ? darks[i] : null));
            }
            else
            {
                screens.Add(new MockupScreenDto(darks[i].Name, darks[i], null));
            }
        }
    }

    // The name with its theme word replaced by a marker (the pairing key), and whether the word is "dark"; null when the name has no theme word.
    private static (string Key, bool IsDark)? ThemeOf(string name)
    {
        var match = ThemeWord().Matches(Path.GetFileNameWithoutExtension(name)).LastOrDefault();
        if (match is null)
        {
            return null;
        }

        var stem = Path.GetFileNameWithoutExtension(name);
        var key = string.Concat(stem.AsSpan(0, match.Groups[1].Index), "\u0001", stem.AsSpan(match.Groups[1].Index + match.Groups[1].Length)) + Path.GetExtension(name);
        return (key, match.Groups[1].Value.Equals("dark", StringComparison.OrdinalIgnoreCase));
    }

    [GeneratedRegex(@"(?:^|[.\-_])(light|dark)(?=$|[.\-_])", RegexOptions.IgnoreCase)]
    private static partial Regex ThemeWord();
}
