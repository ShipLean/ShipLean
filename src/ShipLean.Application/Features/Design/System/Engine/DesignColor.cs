using System.Globalization;

namespace ShipLean.Application.Features.Design;

// Colours a repository writes as hex, rgb() or hsl(), and the WCAG contrast between two of them. Anything else, or a colour that isn't opaque,
// is not read: it is a literal with no contrast.
internal static class DesignColor
{
    public static DesignRgb? Parse(string? value)
    {
        var text = value?.Trim() ?? string.Empty;
        if (text.StartsWith('#'))
        {
            return ParseHex(text[1..]);
        }

        var open = text.IndexOf('(', StringComparison.Ordinal);
        if (open <= 0 || !text.EndsWith(')'))
        {
            return null;
        }

        var arguments = Arguments(text[(open + 1)..^1]);
        return text[..open].Trim().ToLowerInvariant() switch
        {
            "rgb" or "rgba" => ParseRgb(arguments),
            "hsl" or "hsla" => ParseHsl(arguments),
            _ => null,
        };
    }

    public static decimal Contrast(DesignRgb first, DesignRgb second)
    {
        var a = Luminance(first);
        var b = Luminance(second);
        var ratio = (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
        return (decimal)(Math.Floor(ratio * 100) / 100);
    }

    private static double Luminance(DesignRgb color)
        => (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

    private static double Linear(double channel)
    {
        var c = channel / 255;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    private static DesignRgb? ParseHex(string digits)
    {
        if (digits.Length is not (3 or 4 or 6 or 8) || !digits.All(char.IsAsciiHexDigit))
        {
            return null;
        }

        var wide = digits.Length > 4;
        var step = wide ? 2 : 1;
        var channels = new double[digits.Length / step];
        for (var i = 0; i < channels.Length; i++)
        {
            var part = wide ? digits.Substring(i * 2, 2) : new string(digits[i], 2);
            channels[i] = int.Parse(part, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }

        return channels.Length == 4 && channels[3] < 255 ? null : new DesignRgb(channels[0], channels[1], channels[2]);
    }

    // The channels of "a, b, c", "a b c" and "a b c / alpha". The alpha is last, and null when there is none.
    private static string[] Arguments(string inner)
    {
        var slash = inner.IndexOf('/', StringComparison.Ordinal);
        var main = slash < 0 ? inner : inner[..slash];
        var parts = main.Split([',', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        if (slash >= 0)
        {
            parts.Add(inner[(slash + 1)..].Trim());
        }

        return [.. parts];
    }

    private static DesignRgb? ParseRgb(string[] arguments)
    {
        if (!IsOpaque(arguments) || arguments.Length < 3)
        {
            return null;
        }

        var channels = arguments.Take(3).Select(a => Number(a, 1, 255)).ToList();
        return channels.Any(c => c is null) ? null : new DesignRgb(channels[0]!.Value, channels[1]!.Value, channels[2]!.Value);
    }

    private static DesignRgb? ParseHsl(string[] arguments)
    {
        if (!IsOpaque(arguments) || arguments.Length < 3)
        {
            return null;
        }

        var hue = Number(arguments[0].Replace("deg", string.Empty, StringComparison.OrdinalIgnoreCase), 1, 360);
        var saturation = Number(arguments[1], 100, 1);
        var lightness = Number(arguments[2], 100, 1);
        if (hue is null || saturation is null || lightness is null)
        {
            return null;
        }

        var h = (((hue.Value % 360) + 360) % 360) / 30;
        var s = Math.Clamp(saturation.Value, 0, 1);
        var l = Math.Clamp(lightness.Value, 0, 1);
        var a = s * Math.Min(l, 1 - l);
        return new DesignRgb(Channel(0, h, a, l), Channel(8, h, a, l), Channel(4, h, a, l));
    }

    private static double Channel(int offset, double h, double a, double l)
    {
        var k = (offset + h) % 12;
        return 255 * (l - (a * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1))));
    }

    private static bool IsOpaque(string[] arguments)
    {
        if (arguments.Length < 4)
        {
            return true;
        }

        var alpha = Number(arguments[3], 1, 1);
        return alpha is >= 1;
    }

    // A plain number is divided by plainDivisor; a percentage is that share of percentFull.
    private static double? Number(string text, double plainDivisor, double percentFull)
    {
        var percent = text.EndsWith('%');
        var digits = percent ? text[..^1] : text;
        if (!double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return null;
        }

        return percent ? value / 100 * percentFull : value / plainDivisor;
    }
}
