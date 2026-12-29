using System.Globalization;
using System.Text.RegularExpressions;

namespace ShipLean.Core;

// How a number of tokens is written and read (SHIP-177 contract C4). TypeScript twin: @shiplean/core/tokens; both run
// DtoFixtures/estimates/token-format-cases.json.
public static partial class TokenFormat
{
    // The largest estimate the store takes.
    private const long MaxTokens = 999_000_000_000_000;

    // Each suffix and the number of zeros it stands for, largest first.
    private static readonly (char Suffix, int Zeros)[] Suffixes = [('t', 12), ('b', 9), ('m', 6), ('k', 3)];

    // At most three significant digits, half rounding away from zero: 850, 12.4k, 1.25m.
    public static string Format(long tokens)
    {
        // Rounding in whole numbers first, so that 999,950 becomes 1m and not 1000k.
        var step = PowerOfTen(Math.Max(0, tokens.ToString(CultureInfo.InvariantCulture).Length - 3));
        var rounded = (tokens + (step / 2)) / step * step;
        foreach (var (suffix, zeros) in Suffixes)
        {
            var unit = PowerOfTen(zeros);
            if (rounded >= unit)
            {
                return string.Create(CultureInfo.InvariantCulture, $"{(decimal)rounded / unit:0.##}{suffix}");
            }
        }

        return rounded.ToString(CultureInfo.InvariantCulture);
    }

    // Empty is null (not estimated); anything that isn't a whole number of tokens up to the limit is refused. A comma only groups
    // thousands: 1,5k is refused, because reading it as 15k would be ten times what someone who writes decimal commas meant.
    public static bool TryParse(string? text, out long? tokens)
    {
        tokens = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        var match = Number().Match(text.Trim());
        if (!match.Success)
        {
            return false;
        }

        var suffix = match.Groups["suffix"].Value;
        var zeros = suffix.Length == 0 ? 0 : Array.Find(Suffixes, s => s.Suffix == char.ToLowerInvariant(suffix[0])).Zeros;
        // The digits are shifted as text, so no fraction is ever rounded away.
        var decimals = match.Groups["fraction"].Value.TrimEnd('0');
        if (decimals.Length > zeros)
        {
            return false;
        }

        var digits = match.Groups["whole"].Value.Replace(",", string.Empty, StringComparison.Ordinal) + decimals.PadRight(zeros, '0');
        if (!long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value > MaxTokens)
        {
            return false;
        }

        tokens = value;
        return true;
    }

    private static long PowerOfTen(int zeros) => Enumerable.Range(0, zeros).Aggregate(1L, (power, _) => power * 10);

    // [0-9] and both cases spelled out: \d takes Arabic digits, and ignoring case takes the Kelvin sign as a k.
    [GeneratedRegex(@"^(?<whole>[0-9]{1,3}(?:,[0-9]{3})+|[0-9]+)(?:\.(?<fraction>[0-9]+))?\s*(?<suffix>[kmbtKMBT])?\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Number();
}
