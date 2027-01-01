using ShipLean.Application.WorkItems;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.UnitTest.WorkItems;

[TestFixture]
public class FeatureFieldRulesTests
{
    private static readonly FeatureMeasure Decided = new("Demos watched", "2 a week", "5 a week", "31 Jan 2027", "the analytics dashboard", null);

    [TestCase("To confirm")]
    [TestCase("To confirm. Suggested: 5 a week")]
    [TestCase("To confirm with sales")]
    [TestCase("(to confirm)")]
    [TestCase("6 a week (to confirm)")]
    [TestCase("6 a week, to confirm.")]
    [TestCase("5 a week, TO BE CONFIRMED by Sam")]
    [TestCase("tbc")]
    [TestCase("(TBC).")]
    [TestCase("TBD")]
    [TestCase("[tbd]")]
    [TestCase("Unknown")]
    [TestCase("unknown!")]
    [TestCase("n/a")]
    [TestCase("N/A.")]
    public void Measure_WhenPartIsAPlaceholder_ShouldRefuse(string text)
    {
        var result = new FeatureMeasureResult(text, new DateOnly(2027, 1, 20), null);

        Refusal(Decided with { What = text }).ShouldBe($"The measure's what can't be \"{text}\". Decide it now; the owner can change it later.");
        Refusal(Decided with { Today = text }).ShouldStartWith("The measure's today can't be");
        Refusal(Decided with { Target = text }).ShouldStartWith("The measure's target can't be");
        Refusal(Decided with { By = text }).ShouldStartWith("The measure's by can't be");
        Refusal(Decided with { Source = text }).ShouldStartWith("The measure's source can't be");
        Refusal(Decided with { Result = result }).ShouldStartWith("The measure's result value can't be");
    }

    [TestCase("Requests with status unknown")]
    [TestCase("Orders confirmed to customers")]
    [TestCase("Time to confirm an order")]
    [TestCase("Seconds to confirm a booking")]
    public void Measure_WhenPartOnlyMentionsAPlaceholderWord_ShouldAccept(string text)
    {
        Should.NotThrow(() => FeatureFieldRules.CheckMeasure(WorkItemTypeId.Feature, Decided with { What = text }));
    }

    [Test]
    public void Measure_WhenPartIsMissingTooLongOrTwoLines_ShouldRefuse()
    {
        Refusal(Decided with { By = null! }).ShouldBe("The measure needs its by.");
        Refusal(Decided with { What = new string('w', 301) }).ShouldBe("The measure's what is one line of at most 300 characters.");
        Refusal(Decided with { Source = new string('s', 201) }).ShouldBe("The measure's source is one line of at most 200 characters.");
        foreach (var lineBreak in "\n\u2028\u2029")
        {
            Refusal(Decided with { Today = $"two{lineBreak}lines" }).ShouldBe("The measure's today is one line of at most 200 characters.");
        }

        Refusal(Decided with { Result = new FeatureMeasureResult("4", default, null) }).ShouldBe("The measure's result needs the day it was read (on).");
        Should.NotThrow(() => FeatureFieldRules.CheckMeasure(WorkItemTypeId.Feature, Decided with { What = new string('w', 300), Source = new string('s', 200) }));
    }

    [Test]
    public void Measure_WhenAPartIsRefused_ShouldNameThePartInTheField()
    {
        var day = new DateOnly(2027, 1, 20);

        Error(Decided with { What = "tbc" }).Field.ShouldBe("measure.what");
        Error(Decided with { Today = "" }).Field.ShouldBe("measure.today");
        Error(Decided with { Target = new string('t', 201) }).Field.ShouldBe("measure.target");
        Error(Decided with { By = "tbc" }).Field.ShouldBe("measure.by");
        Error(Decided with { Source = "tbc" }).Field.ShouldBe("measure.source");
        Error(Decided with { Result = new FeatureMeasureResult("tbc", day, null) }).Field.ShouldBe("measure.result.value");
        Error(Decided with { Result = new FeatureMeasureResult("4", default, null) }).Field.ShouldBe("measure.result.on");
    }

    [Test]
    public void Measure_WhenNotAFeature_ShouldRefuse()
    {
        var error = Should.Throw<ApiException>(() => FeatureFieldRules.CheckMeasure(WorkItemTypeId.Story, Decided));

        error.Message.ShouldBe("Only a Feature has a measure.");
        error.Field.ShouldBe("measure");
    }

    private static string Refusal(FeatureMeasure measure) => Error(measure).Message;

    private static ApiException Error(FeatureMeasure measure)
        => Should.Throw<ApiException>(() => FeatureFieldRules.CheckMeasure(WorkItemTypeId.Feature, FeatureFieldRules.MeasureOrNull(measure)));
}
