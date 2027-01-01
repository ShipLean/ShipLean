using ShipLean.Contracts.WorkItems;
using ShipLean.Core;

namespace ShipLean.Application.WorkItems;

// The measure a WorkItemDto carries. The Postgres reads and the in-memory fake both build it here.
public static class FeatureMeasureView
{
    public static FeatureMeasureDto? Of(FeatureMeasure? measure, DateTimeOffset now, TimeZoneInfo zone) => measure is null
        ? null
        : new FeatureMeasureDto(measure.What, measure.Today, measure.Target, measure.By, measure.Source, ResultOf(measure.Result, now, zone));

    private static FeatureMeasureResultDto? ResultOf(FeatureMeasureResult? result, DateTimeOffset now, TimeZoneInfo zone) => result is null
        ? null
        : new FeatureMeasureResultDto(result.Value, result.On, DisplayDate.ShortDay(DisplayDate.StartOfDay(result.On, zone), now, zone), result.Met);
}
