using System.Globalization;

namespace ShipLean.Application.Features.Design;

internal static class DesignSizes
{
    // The number of "12px" or "10.5px"; null for any other value.
    public static decimal? Px(string? value)
    {
        var text = value?.Trim() ?? string.Empty;
        return text.EndsWith("px", StringComparison.OrdinalIgnoreCase)
               && decimal.TryParse(text[..^2], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var px)
            ? px
            : null;
    }
}
