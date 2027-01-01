using System.ComponentModel;
using System.Globalization;
using System.Text.Json.Serialization;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.WebApi.Features.Mcp.Tools;

public sealed record MeasureResultInput
{
    [JsonPropertyName("value"), Description("What the measure came to, such as \"62 a week\". At most 200 characters.")]
    public string? Value { get; init; }

    [JsonPropertyName("on"), Description("The day the number was read, as yyyy-MM-dd.")]
    public string? On { get; init; }

    [JsonPropertyName("met"), Description("Whether it meets the target. Leave out when that is not known.")]
    public bool? Met { get; init; }

    public FeatureMeasureResult Over(FeatureMeasureResult? stored) => new(
        Value ?? stored?.Value ?? "",
        On is null ? stored?.On ?? default : Day(On),
        Met ?? stored?.Met);

    private static DateOnly Day(string text)
        => DateOnly.TryParseExact(text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day
            : throw ApiException.Validation("The measure's result needs the day it was read (on) as yyyy-MM-dd.", "measure");
}
