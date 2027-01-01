using System.Text;
using ShipLean.Application.Features.Demos.Upload;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;

namespace ShipLean.UnitTest.Demos;

// K8's chapters part: each rule, by the one thing that breaks it.
[TestFixture]
public class DemoChaptersFileTests
{
    private static ReadOnlySpan<byte> Json(string text) => Encoding.UTF8.GetBytes(text);

    private const string FeaturesShape =
        """
        "features": [{"key": "SHIP-101", "screensChanged": true, "clips": 2}, {"key": "SHIP-102", "screensChanged": true, "clips": 0, "noClipsReason": "The phone app can't run here."}]
        """;

    private static string Doc(string chapters, string duration = "142.6", string features = "")
        => $$"""{"durationSeconds": {{duration}}, "chapters": [{{chapters}}], "features": [{{features}}]}""";

    // A valid file but for its features list.
    private static string WithFeatures(string features) => Doc("""{"title":"Intro","startSeconds":0}""", features: features);

    private static string WithAnalytics(string value) => $$"""{"durationSeconds": 8, "chapters": [{"title":"Intro","startSeconds":0}], "features": [], "analytics": {{value}}}""";

    private static ApiException Refused(string json)
    {
        var error = Should.Throw<ApiException>(() => DemoChaptersFile.Parse(Json(json)));
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe("chapters");
        return error;
    }

    [Test]
    public void Parse_WhenValid_ShouldKeepEveryChapter()
    {
        var file = DemoChaptersFile.Parse(Json(Doc("""{"title":"Intro","startSeconds":0},{"title":"Checkout v2","startSeconds":15.2,"featureKey":"SHIP-101"}""", features: """{"key":"SHIP-101","screensChanged":true,"clips":2}""")));

        file.DurationSeconds.ShouldBe(142.6m);
        file.Chapters.Select(c => c.Title).ShouldBe(["Intro", "Checkout v2"]);
        file.Chapters.Select(c => c.StartSeconds).ShouldBe([0m, 15.2m]);
        file.Chapters.Select(c => c.FeatureKey).ShouldBe([null, "SHIP-101"]);
    }

    [TestCase("read")]
    [TestCase("unreachable")]
    [TestCase("notSetUp")]
    public void Parse_WhenAnalyticsIsAnAllowedValue_ShouldKeepIt(string analytics)
    {
        DemoChaptersFile.Parse(Json(WithAnalytics($"\"{analytics}\""))).Analytics.ShouldBe(analytics);
    }

    [Test]
    public void Parse_WhenAnalyticsIsAbsentOrNull_ShouldLeaveItNull()
    {
        DemoChaptersFile.Parse(Json(Doc("""{"title":"Intro","startSeconds":0}"""))).Analytics.ShouldBeNull();
        DemoChaptersFile.Parse(Json(WithAnalytics("null"))).Analytics.ShouldBeNull();
    }

    [TestCase("notReported")]
    [TestCase("Read")]
    [TestCase("")]
    public void Parse_WhenAnalyticsIsUnknown_ShouldRefuseNamingTheAllowedValues(string analytics)
    {
        var error = Refused(WithAnalytics($"\"{analytics}\""));

        error.Message.ShouldBe("The chapters' analytics must be \"read\", \"unreachable\" or \"notSetUp\".");
    }

    [Test]
    public void Parse_WhenTwoHundredChapters_ShouldBeValid()
    {
        var chapters = string.Join(",", Enumerable.Range(0, 200).Select(i => $$"""{"title":"C{{i}}","startSeconds":{{i}}}"""));

        DemoChaptersFile.Parse(Json(Doc(chapters, "1000"))).Chapters.Count.ShouldBe(200);
    }

    [TestCase("not json")]
    [TestCase("")]
    [TestCase("[]")]
    [TestCase("""{"durationSeconds": "long", "chapters": []}""")]
    public void Parse_WhenNotTheShape_ShouldBeValidation(string json)
    {
        var error = Refused(json);

        error.Message.ShouldContain("chapters");
    }

    [Test]
    public void Parse_WhenNoChaptersKey_ShouldBeValidation()
    {
        var error = Refused("""{"durationSeconds": 10}""");

        error.Message.ShouldContain("chapters list");
    }

    [TestCase("0")]
    [TestCase("-3")]
    public void Parse_WhenDurationNotAbove0_ShouldBeValidation(string duration)
    {
        var error = Refused(Doc("""{"title":"Intro","startSeconds":0}""", duration));

        error.Message.ShouldContain("durationSeconds");
    }

    [Test]
    public void Parse_WhenNoChapters_ShouldBeValidation()
    {
        var error = Refused(Doc(string.Empty));

        error.Message.ShouldContain("1 to 200");
    }

    [Test]
    public void Parse_WhenMoreThanTwoHundredChapters_ShouldBeValidation()
    {
        var chapters = string.Join(",", Enumerable.Range(0, 201).Select(i => $$"""{"title":"C{{i}}","startSeconds":{{i}}}"""));

        var error = Refused(Doc(chapters));

        error.Message.ShouldContain("1 to 200");
    }

    [Test]
    public void Parse_WhenFirstNotAt0_ShouldBeValidation()
    {
        var error = Refused(Doc("""{"title":"Intro","startSeconds":0.5}"""));

        error.Message.ShouldContain("first chapter must start at 0");
    }

    [Test]
    public void Parse_WhenNotAscending_ShouldBeValidation()
    {
        var error = Refused(Doc("""{"title":"A","startSeconds":0},{"title":"B","startSeconds":20},{"title":"C","startSeconds":10}"""));

        error.Message.ShouldContain("Chapter 3 must start after chapter 2");
    }

    [Test]
    public void Parse_WhenTwoStartTogether_ShouldBeValidation()
    {
        var error = Refused(Doc("""{"title":"A","startSeconds":0},{"title":"B","startSeconds":5},{"title":"C","startSeconds":5}"""));

        error.Message.ShouldContain("Chapter 3 must start after chapter 2");
    }

    [Test]
    public void Parse_WhenAChapterStartsAtTheDuration_ShouldBeValidation()
    {
        var error = Refused(Doc("""{"title":"A","startSeconds":0},{"title":"B","startSeconds":142.6}"""));

        error.Message.ShouldContain("before the video ends");
    }

    [Test]
    public void Parse_WhenAChapterStartsPastTheDuration_ShouldBeValidation()
    {
        var error = Refused(Doc("""{"title":"A","startSeconds":0},{"title":"B","startSeconds":500}"""));

        error.Message.ShouldContain("before the video ends");
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Parse_WhenTitleBlank_ShouldBeValidation(string title)
    {
        var error = Refused(Doc($$"""{"title":"{{title}}","startSeconds":0}"""));

        error.Message.ShouldContain("title of 1 to 200");
    }

    [Test]
    public void Parse_WhenTitleMissing_ShouldBeValidation()
    {
        var error = Refused(Doc("""{"startSeconds":0}"""));

        error.Message.ShouldContain("title of 1 to 200");
    }

    [Test]
    public void Parse_WhenTitleIs201Characters_ShouldBeValidation()
    {
        var title = new string('a', 201);
        var error = Refused(Doc($$"""{"title":"{{title}}","startSeconds":0}"""));

        error.Message.ShouldContain("title of 1 to 200");
    }

    [Test]
    public void Parse_WhenTitleIs200Characters_ShouldBeValid()
    {
        var title = new string('a', 200);

        DemoChaptersFile.Parse(Json(Doc($$"""{"title":"{{title}}","startSeconds":0}"""))).Chapters.Count.ShouldBe(1);
    }

    [TestCase("a\\nb")]
    [TestCase("a\\u0000b")]
    [TestCase("a\\tb")]
    public void Parse_WhenTitleHoldsAControlCharacter_ShouldBeValidation(string escaped)
    {
        var error = Refused(Doc($$"""{"title":"{{escaped}}","startSeconds":0}"""));

        error.Message.ShouldContain("control character");
    }

    [Test]
    public void Parse_WhenAChapterIsNull_ShouldBeValidation()
    {
        var error = Refused(Doc("null"));

        error.Message.ShouldContain("Chapter 1");
    }

    [Test]
    public void Parse_WhenFeatureKeyBlank_ShouldBeValidation()
    {
        var error = Refused(Doc("""{"title":"A","startSeconds":0,"featureKey":" "}"""));

        error.Message.ShouldContain("featureKey");
    }

    [Test]
    public void Parse_WhenFeaturesAreValid_ShouldKeepThemWithCleanKeysAndReasons()
    {
        var file = DemoChaptersFile.Parse(Json(Doc(
            """{"title":"A","startSeconds":0,"featureKey":"SHIP-101"}""",
            features: """{"key":" ship-101 ","screensChanged":true,"clips":2},{"key":"SHIP-102","screensChanged":true,"clips":0,"noClipsReason":" No phone. "},{"key":"SHIP-103","screensChanged":false,"clips":0}""")));

        file.Features.ShouldBe(
        [
            new DemoFeatureScreensJson("SHIP-101", true, 2), new DemoFeatureScreensJson("SHIP-102", true, 0, "No phone."), new DemoFeatureScreensJson("SHIP-103", false, 0),
        ]);
    }

    [Test]
    public void Parse_WhenFeaturesIsMissing_ShouldRefuseShowingTheShape()
    {
        var error = Refused("""{"durationSeconds": 10, "chapters": [{"title":"A","startSeconds":0}]}""");

        error.Message.ShouldBe($"The chapters part has no features list. chapters.json needs one entry for each Feature the video has a chapter about, like {FeaturesShape}.");
    }

    [Test]
    public void Parse_WhenNotJson_ShouldRefuseShowingTheShape()
    {
        var error = Refused(WithFeatures("""{"key":"SHIP-101","screensChanged":"yes","clips":2}"""));

        error.Message.ShouldContain(FeaturesShape);
    }

    [TestCase("""{"key":"SHIP-101","clips":2}""")]
    [TestCase("""{"key":"SHIP-101","screensChanged":null,"clips":2}""")]
    public void Parse_WhenAnEntryDoesNotSayScreensChanged_ShouldRefuseShowingTheShape(string entry)
    {
        var error = Refused(WithFeatures(entry));

        error.Message.ShouldStartWith("SHIP-101's entry in the features list doesn't say screensChanged");
        error.Message.ShouldContain(FeaturesShape);
    }

    [TestCase("""{"key":"SHIP-101","screensChanged":false}""")]
    [TestCase("""{"key":"SHIP-101","screensChanged":true,"noClipsReason":"No phone."}""")]
    public void Parse_WhenAnEntryDoesNotSayClips_ShouldRefuseShowingTheShape(string entry)
    {
        var error = Refused(WithFeatures(entry));

        error.Message.ShouldStartWith("SHIP-101's entry in the features list doesn't say clips");
        error.Message.ShouldContain(FeaturesShape);
    }

    [TestCase("""{"screensChanged":false,"clips":0}""")]
    [TestCase("""{"key":" ","screensChanged":false,"clips":0}""")]
    [TestCase("null")]
    public void Parse_WhenAnEntryHasNoKey_ShouldRefuseShowingTheShape(string entry)
    {
        var error = Refused(WithFeatures(entry));

        error.Message.ShouldStartWith("Entry 1 of the features list has no key.");
        error.Message.ShouldContain(FeaturesShape);
    }

    [Test]
    public void Parse_WhenAChaptersFeatureHasNoEntry_ShouldRefuseShowingTheShape()
    {
        var error = Refused(Doc("""{"title":"A","startSeconds":0,"featureKey":"ship-102"}""", features: """{"key":"SHIP-101","screensChanged":true,"clips":2}"""));

        error.Message.ShouldStartWith("A chapter names SHIP-102, which has no entry in the features list.");
        error.Message.ShouldContain(FeaturesShape);
    }

    [Test]
    public void Parse_WhenAKeyIsTwice_ShouldRefuseShowingTheShape()
    {
        var error = Refused(WithFeatures("""{"key":"SHIP-101","screensChanged":true,"clips":2},{"key":"ship-101","screensChanged":false,"clips":0}"""));

        error.Message.ShouldStartWith("The features list has SHIP-101 twice.");
        error.Message.ShouldContain(FeaturesShape);
    }

    [Test]
    public void Parse_WhenClipsIsBelow0_ShouldRefuseShowingTheShape()
    {
        var error = Refused(WithFeatures("""{"key":"SHIP-101","screensChanged":false,"clips":-1}"""));

        error.Message.ShouldStartWith("SHIP-101's clips can't be below 0.");
        error.Message.ShouldContain(FeaturesShape);
    }

    [TestCase("""{"key":"SHIP-101","screensChanged":true,"clips":0}""")]
    [TestCase("""{"key":"SHIP-101","screensChanged":true,"clips":0,"noClipsReason":"  "}""")]
    public void Parse_WhenScreensChangedWithNoClipsAndNoReason_ShouldRefuseShowingTheShape(string entry)
    {
        var error = Refused(WithFeatures(entry));

        error.Message.ShouldStartWith("SHIP-101 changed a screen but the video has 0 clips of it");
        error.Message.ShouldContain(FeaturesShape);
    }

    [Test]
    public void Parse_WhenTheReasonIs301Characters_ShouldRefuseShowingTheShape()
    {
        var error = Refused(WithFeatures(WithReason(new string('a', 301))));

        error.Message.ShouldStartWith("SHIP-101's noClipsReason must be one line of at most 300 characters.");
        error.Message.ShouldContain(FeaturesShape);
    }

    [TestCase("a\\nb")]
    [TestCase("a\\u0000b")]
    public void Parse_WhenTheReasonHoldsAControlCharacter_ShouldRefuseShowingTheShape(string escaped)
    {
        var error = Refused(WithFeatures(WithReason(escaped)));

        error.Message.ShouldStartWith("SHIP-101's noClipsReason must be one line of at most 300 characters.");
        error.Message.ShouldContain(FeaturesShape);
    }

    [Test]
    public void Parse_WhenTheReasonIs300Characters_ShouldBeValid()
    {
        var reason = new string('a', 300);

        DemoChaptersFile.Parse(Json(WithFeatures(WithReason(reason)))).Features!.Single().NoClipsReason.ShouldBe(reason);
    }

    private static string WithReason(string reason) => $$"""{"key":"SHIP-101","screensChanged":true,"clips":0,"noClipsReason":"{{reason}}"}""";

    [Test]
    public void Parse_WhenAChaptersFeatureKeyIsLowerCaseWithSpaces_ShouldStoreItAsTheFeaturesListDoes()
    {
        var file = DemoChaptersFile.Parse(Json(Doc(
            """{"title":"A","startSeconds":0,"featureKey":" ship-101 "}""", features: """{"key":"ship-101","screensChanged":true,"clips":2}""")));

        file.Chapters.Single().FeatureKey.ShouldBe("SHIP-101");
        file.Features!.Single().Key.ShouldBe("SHIP-101");
    }
}
