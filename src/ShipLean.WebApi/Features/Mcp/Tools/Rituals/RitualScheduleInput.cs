using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Rituals;

// The New ritual page's schedule picker, with days by name.
public sealed record RitualScheduleInput
{
    [JsonPropertyName("kind"), Description("every_day, days_of_week, monthly, every_hours or custom.")]
    public string? Kind { get; init; }

    [JsonPropertyName("time"), Description("HH:mm in the user's own time zone (the preview says which). Needed by every kind but custom; for every_hours it is when the hours are counted from.")]
    public string? Time { get; init; }

    [JsonPropertyName("days"), Description("For days_of_week: day names, such as [\"monday\", \"friday\"].")]
    public IReadOnlyList<string>? Days { get; init; }

    [JsonPropertyName("day_of_month"), Description("For monthly: 1 to 27.")]
    public int? DayOfMonth { get; init; }

    [JsonPropertyName("every_hours"), Description("For every_hours: 1, 2, 3, 4, 6, 8 or 12.")]
    public int? EveryHours { get; init; }

    [JsonPropertyName("cron"), Description("For custom: a five-field cron in UTC, at most one run an hour.")]
    public string? Cron { get; init; }
}
