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

    [JsonPropertyName("on"), Description("The day the number was read, as yyyy-MM-dd. Needed with every new value.")]
    public string? On { get; init; }

    [JsonPropertyName("met"), Description("Whether it meets the target. Leave out when that is not known: a new value never keeps the old answer.")]
    public bool? Met { get; init; }

    // A different value is a new reading, so the stored day and verdict never carry over to it. A day left out stays empty, which
    // CheckMeasure refuses.
    public FeatureMeasureResult Over(FeatureMeasureResult? stored)
    {
        var kept = Value is null || Value.Trim() == stored?.Value ? stored : null;
        return new(
            Value ?? kept?.Value ?? "",
            On is null ? kept?.On ?? default : Day(On),
            Met ?? kept?.Met);
    }

    private static DateOnly Day(string text)
        => DateOnly.TryParseExact(text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day
            : throw ApiException.Validation("The measure's result needs the day it was read (on) as yyyy-MM-dd.", "measure.result.on");
}
