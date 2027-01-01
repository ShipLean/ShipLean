using System.Text.Json;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Usage;
using ShipLean.WebApi.Features.WorkItems;

namespace ShipLean.UnitTest.Usage;

[TestFixture]
public class FeatureFieldUsageTests
{
    private const string Measure = """{"what":"w","result":null}""";
    private const string WithResult = """{"what":"w","result":{"value":"24%","on":"2027-01-31","met":true}}""";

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
        var events = FeatureFieldUsage.EventsOf([Change("measure", WithResult, WithResult.Replace("\"w\"", "\"x\"", StringComparison.Ordinal))]);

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
