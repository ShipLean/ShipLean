using System.Text.Json;
using ShipLean.Application.WorkItems;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Usage;
using ShipLean.Contracts.WorkItems;
using ShipLean.WebApi.Features.WorkItems;

namespace ShipLean.UnitTest.Usage;

[TestFixture]
public class FeatureFieldUsageTests
{
    private static readonly FeatureMeasure Decided = new("w", "0%", "20%", "31 Jan 2027", "the dashboard", null);

    // As a write records it: the measure's one line, in JSON.
    private static readonly string Measure = Recorded(Decided);
    private static readonly string WithResult = Recorded(Decided with { Result = new FeatureMeasureResult("24%", new DateOnly(2027, 1, 31), true) });

    private static string Recorded(FeatureMeasure measure) => JsonSerializer.Serialize(FeatureMeasureText.Line(measure));

    private static FieldChange Change(string field, string from, string to)
        => new(field, Json(from), Json(to), null, null);

    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement.Clone();

    [Test]
    public void EventsOf_WhenGoalAndMeasureAreSet_ShouldNameBoth()
    {
        var events = FeatureFieldUsage.EventsOf([Change("goal", "\"\"", "\"Two taps\""), Change("measure", "null", Measure)]);

        events.ShouldBe([UsageEventNames.FeatureGoalSaved, UsageEventNames.FeatureMeasureSaved]);
    }

    [Test]
    public void EventsOf_WhenAResultIsAdded_ShouldNameTheResultToo()
    {
        var events = FeatureFieldUsage.EventsOf([Change("measure", Measure, WithResult)]);

        events.ShouldBe([UsageEventNames.FeatureMeasureSaved, UsageEventNames.FeatureMeasureResultSaved]);
    }

    [Test]
    public void EventsOf_WhenTheStoredResultIsWrittenAgain_ShouldNotNameTheResult()
    {
        var events = FeatureFieldUsage.EventsOf([Change("measure", WithResult, Recorded(Decided with { What = "x", Result = new FeatureMeasureResult("24%", new DateOnly(2027, 1, 31), true) }))]);

        events.ShouldBe([UsageEventNames.FeatureMeasureSaved]);
    }

    [Test]
    public void EventsOf_WhenFieldsAreClearedOrOthersChange_ShouldBeEmpty()
    {
        var events = FeatureFieldUsage.EventsOf(
            [Change("goal", "\"Two taps\"", "\"\""), Change("measure", WithResult, "null"), Change("title", "\"a\"", "\"b\"")]);

        events.ShouldBeEmpty();
    }
}
