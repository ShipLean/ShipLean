using System.Text.Json;
using ShipLean.Application.WorkItems;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.WebApi.Features.Mcp.Tools;

namespace ShipLean.UnitTest.Mcp;

[TestFixture]
public class MeasureInputTests
{
    private static readonly FeatureMeasureResult StoredResult = new("4 a week", new DateOnly(2027, 1, 20), false);
    private static readonly FeatureMeasure Stored = new("Demos watched", "2 a week", "5 a week", "31 Jan 2027", "the analytics dashboard", StoredResult);

    [Test]
    public void Over_WhenNothingIsStored_ShouldTakeEveryPartFromTheJson()
    {
        var input = Read("""
            {"what":"Checkouts","today":"0 a week","target":"50 a week","by":"30 Nov 2026","source":"the dashboard","result":{"value":"62 a week","on":"2026-11-20","met":true}}
            """);

        input.Over(null).ShouldBe(new FeatureMeasure(
            "Checkouts", "0 a week", "50 a week", "30 Nov 2026", "the dashboard", new FeatureMeasureResult("62 a week", new DateOnly(2026, 11, 20), true)));
    }

    [TestCase("""{}""", "The measure needs its what.")]
    [TestCase("""{"what":"Checkouts"}""", "The measure needs its today.")]
    [TestCase("""{"what":"w","today":"t","target":"t","by":"b"}""", "The measure needs its source.")]
    [TestCase("""{"what":"w","today":"t","target":"t","by":"b","source":"s","result":{"on":"2026-11-20"}}""", "The measure needs its result value.")]
    [TestCase("""{"what":"w","today":"t","target":"t","by":"b","source":"s","result":{"value":"62"}}""", "The measure's result needs the day it was read (on).")]
    public void Over_WhenNothingIsStoredAndAPartIsLeftOut_ShouldBeRefusedByTheRules(string json, string message)
    {
        var measure = Read(json).Over(null);

        Should.Throw<ApiException>(() => FeatureFieldRules.CheckMeasure(WorkItemTypeId.Feature, measure)).Message.ShouldBe(message);
    }

    [Test]
    public void Over_WhenOneIsStored_ShouldKeepThePartsLeftOut()
    {
        new MeasureInput().Over(Stored).ShouldBe(Stored);
        new MeasureInput { Today = "New" }.Over(Stored).ShouldBe(Stored with { Today = "New" });
        new MeasureInput { What = " Demos watched ", Target = " 5 a week " }.Over(Stored).Result.ShouldBe(StoredResult);
        new MeasureInput { By = "New" }.Over(Stored).ShouldBe(Stored with { By = "New" });
        new MeasureInput { Source = "New" }.Over(Stored).ShouldBe(Stored with { Source = "New" });
    }

    [Test]
    public void Over_WhenWhatOrTargetIsNew_ShouldKeepTheResultWithoutItsVerdict()
    {
        new MeasureInput { What = "New" }.Over(Stored).ShouldBe(Stored with { What = "New", Result = StoredResult with { Met = null } });
        new MeasureInput { Target = "New" }.Over(Stored).ShouldBe(Stored with { Target = "New", Result = StoredResult with { Met = null } });
        Read("""{"target":"New","result":{"met":true}}""").Over(Stored).ShouldBe(Stored with { Target = "New", Result = StoredResult with { Met = true } });
    }

    [Test]
    public void Over_WhenOnlyAResultIsGiven_ShouldAddItToTheStoredMeasure()
    {
        Read("""{"result":{"value":"6 a week","on":"2027-01-27"}}""").Over(Stored with { Result = null })
            .ShouldBe(Stored with { Result = new FeatureMeasureResult("6 a week", new DateOnly(2027, 1, 27), null) });
    }

    [Test]
    public void Over_WhenTheResultsValueIsLeftOutOrUnchanged_ShouldKeepTheRestOfTheStoredResult()
    {
        Read("""{"result":{"value":" 4 a week "}}""").Over(Stored).Result.ShouldBe(StoredResult with { Value = " 4 a week " });
        Read("""{"result":{"on":"2027-01-27"}}""").Over(Stored).ShouldBe(Stored with { Result = StoredResult with { On = new DateOnly(2027, 1, 27) } });
        Read("""{"result":{"met":true}}""").Over(Stored).ShouldBe(Stored with { Result = StoredResult with { Met = true } });
    }

    [Test]
    public void Over_WhenTheResultsValueIsNew_ShouldNotKeepTheStoredVerdict()
    {
        Read("""{"result":{"value":"6 a week","on":"2027-01-27"}}""").Over(Stored)
            .ShouldBe(Stored with { Result = new FeatureMeasureResult("6 a week", new DateOnly(2027, 1, 27), null) });
        Read("""{"result":{"value":"6 a week","on":"2027-01-27","met":true}}""").Over(Stored)
            .ShouldBe(Stored with { Result = new FeatureMeasureResult("6 a week", new DateOnly(2027, 1, 27), true) });
    }

    [Test]
    public void Over_WhenTheResultsValueIsNewWithoutItsDay_ShouldBeRefusedByTheRules()
    {
        var measure = Read("""{"result":{"value":"6 a week"}}""").Over(Stored);

        var error = Should.Throw<ApiException>(() => FeatureFieldRules.CheckMeasure(WorkItemTypeId.Feature, measure));

        error.Message.ShouldBe("The measure's result needs the day it was read (on).");
        error.Field.ShouldBe("measure.result.on");
    }

    [TestCase("27 Jan 2027")]
    [TestCase("2027-02-30")]
    [TestCase("")]
    public void Over_WhenTheResultsDayIsNotADay_ShouldRefuse(string on)
    {
        var input = new MeasureInput { Result = new MeasureResultInput { Value = "6 a week", On = on } };

        var error = Should.Throw<ApiException>(() => input.Over(Stored));

        error.Message.ShouldBe("The measure's result needs the day it was read (on) as yyyy-MM-dd.");
        error.Field.ShouldBe("measure.result.on");
    }

    private static MeasureInput Read(string json) => JsonSerializer.Deserialize<MeasureInput>(json)!;
}
