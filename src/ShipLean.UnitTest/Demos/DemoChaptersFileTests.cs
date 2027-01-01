using System.Text;
using ShipLean.Application.Features.Demos.Upload;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;

namespace ShipLean.UnitTest.Demos;

// K8's chapters part: each rule, by the one thing that breaks it.
[TestFixture]
public class DemoChaptersFileTests
{
    private static ReadOnlySpan<byte> Json(string text) => Encoding.UTF8.GetBytes(text);

    private const string FeaturesShape =
        """
        "features": [{"key": "SHIP-101", "screensChanged": true, "screens": 2, "clips": 2, "pictures": 0}, {"key": "SHIP-102", "screensChanged": true, "screens": 1, "clips": 0, "pictures": 1, "noClipsReason": "The phone app can't run here."}]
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
        var file = DemoChaptersFile.Parse(Json(Doc("""{"title":"Intro","startSeconds":0},{"title":"Checkout v2","startSeconds":15.2,"featureKey":"SHIP-101"}""", features: """{"key":"SHIP-101","screensChanged":true,"screens":2,"clips":2,"pictures":0}""")));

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
            features: """{"key":" ship-101 ","screensChanged":true,"screens":2,"clips":2,"pictures":0},{"key":"SHIP-102","screensChanged":true,"screens":1,"clips":0,"pictures":1,"noClipsReason":" No phone. "},{"key":"SHIP-103","screensChanged":false,"clips":0}""")));

        file.Features.ShouldBe(
        [
            new DemoFeatureScreensJson("SHIP-101", true, 2, 2, 0),
            new DemoFeatureScreensJson("SHIP-102", true, 1, 0, 1, "No phone."),
            new DemoFeatureScreensJson("SHIP-103", false, null, 0, null),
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
        var error = Refused(Doc("""{"title":"A","startSeconds":0,"featureKey":"ship-102"}""", features: """{"key":"SHIP-101","screensChanged":true,"screens":2,"clips":2,"pictures":0}"""));

        error.Message.ShouldStartWith("A chapter names SHIP-102, which has no entry in the features list.");
        error.Message.ShouldContain(FeaturesShape);
    }

    [Test]
    public void Parse_WhenAKeyIsTwice_ShouldRefuseShowingTheShape()
    {
        var error = Refused(WithFeatures("""{"key":"SHIP-101","screensChanged":true,"screens":2,"clips":2,"pictures":0},{"key":"ship-101","screensChanged":false,"clips":0}"""));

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

    [TestCase("""{"key":"SHIP-101","screensChanged":true,"screens":1,"clips":0,"pictures":1}""")]
    [TestCase("""{"key":"SHIP-101","screensChanged":true,"screens":1,"clips":0,"pictures":1,"noClipsReason":"  "}""")]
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

    private static string Entry(string answers) => $$"""{"key":"SHIP-101",{{answers}},"noClipsReason":"No phone."}""";

    [TestCase(""" "screensChanged":true,"clips":2,"pictures":0 """, "2 clips but no screens (how many new or changed screens the Feature has). Every")]
    [TestCase(""" "screensChanged":true,"screens":2,"clips":1 """, "1 clip but no pictures (how many of its screens a still picture shows). Every")]
    [TestCase(""" "screensChanged":true,"screens":null,"clips":0,"pictures":null """, "0 clips but no screens (how many new or changed screens the Feature has) and no pictures (how many")]
    public void Parse_WhenScreensChangedAndACountIsLeftOut_ShouldRefuseNamingIt(string answers, string missing)
    {
        var error = Refused(WithFeatures(Entry(answers)));

        error.Message.ShouldStartWith($"SHIP-101 changed a screen, and its entry has {missing}");
        error.Message.ShouldContain(FeaturesShape);
    }

    [Test]
    public void Parse_WhenScreensChangedWith0Screens_ShouldRefuseShowingTheShape()
    {
        var error = Refused(WithFeatures(Entry(""" "screensChanged":true,"screens":0,"clips":1,"pictures":0 """)));

        error.Message.ShouldStartWith("SHIP-101 says screensChanged true but 0 screens.");
        error.Message.ShouldContain(FeaturesShape);
    }

    [TestCase(6, 0, 0, "6 new or changed screens, but the video shows only 0: 0 in a recording (clips) and 0 in a picture (pictures). One recording of 3 screens counts 3 clips.")]
    [TestCase(6, 4, 1, "6 new or changed screens, but the video shows only 5: 4 in a recording (clips) and 1 in a picture (pictures). One recording of 3 screens counts 3 clips.")]
    [TestCase(1, 0, 0, "1 new or changed screen, but the video shows only 0: 0 in a recording (clips) and 0 in a picture (pictures). One recording of 3 screens counts 3 clips.")]
    public void Parse_WhenFewerScreensAreShownThanChanged_ShouldRefuseSayingHowToShowThem(int screens, int clips, int pictures, string numbers)
    {
        var error = Refused(WithFeatures(Entry($$""" "screensChanged":true,"screens":{{screens}},"clips":{{clips}},"pictures":{{pictures}} """)));

        error.Message.ShouldStartWith($"SHIP-101 has {numbers} Every new or changed screen must be seen in the video, and a card, a diagram or text doesn't count.");
        foreach (var source in new[] { "a clip of the screen working", "a screenshot of the running local copy", "git ls-files '*-snapshots/*.png'", "mock-up, tagged \"Mock-up\"" })
        {
            error.Message.ShouldContain(source);
        }

        error.Message.ShouldContain(FeaturesShape);
    }

    [TestCase(6, 6, 0)]
    [TestCase(6, 0, 6)]
    [TestCase(6, 4, 2)]
    [TestCase(1, 3, 0)]
    [TestCase(2147483647, 2147483647, 2147483647)]
    public void Parse_WhenEveryScreenIsShown_ShouldKeepTheNumbers(int screens, int clips, int pictures)
    {
        var file = DemoChaptersFile.Parse(Json(WithFeatures(Entry($$""" "screensChanged":true,"screens":{{screens}},"clips":{{clips}},"pictures":{{pictures}} """))));

        file.Features.ShouldBe([new DemoFeatureScreensJson("SHIP-101", true, screens, clips, pictures, "No phone.")]);
    }

    [Test]
    public void Parse_WhenNoScreenChangedButScreensAreCounted_ShouldRefuseShowingTheShape()
    {
        var error = Refused(WithFeatures("""{"key":"SHIP-101","screensChanged":false,"screens":2,"clips":0}"""));

        error.Message.ShouldStartWith("SHIP-101 says screensChanged false but has 2 screens.");
        error.Message.ShouldContain(FeaturesShape);
    }

    [Test]
    public void Parse_WhenNoScreenChangedWith0Screens_ShouldBeValid()
    {
        var file = DemoChaptersFile.Parse(Json(WithFeatures("""{"key":"SHIP-101","screensChanged":false,"screens":0,"clips":0}""")));

        file.Features.ShouldBe([new DemoFeatureScreensJson("SHIP-101", false, 0, 0, null)]);
    }

    [TestCase("screens")]
    [TestCase("pictures")]
    public void Parse_WhenACountIsBelow0_ShouldRefuseShowingTheShape(string count)
    {
        var error = Refused(WithFeatures($$"""{"key":"SHIP-101","screensChanged":false,"clips":0,"{{count}}":-1}"""));

        error.Message.ShouldStartWith($"SHIP-101's {count} can't be below 0.");
        error.Message.ShouldContain(FeaturesShape);
    }

    // A real agent's file, cut to three Features, with made-up keys and titles: two changed screens, and the video shows one of them only as text cards.
    [Test]
    public void Parse_WhenTheFileIsOneWhoseVideoShowedTextForScreens_ShouldRefuseNamingTheFirstSuchFeature()
    {
        var error = Refused(File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "ShipLean.UnitTest", "Demos", "Fixtures", "chapters-text-for-screens.json")));

        error.Message.ShouldStartWith("SHIP-201 changed a screen, and its entry has 0 clips but no screens (how many new or changed screens the Feature has) and no pictures");
        error.Message.ShouldContain("a card, a diagram or text doesn't count");
        error.Message.ShouldContain(FeaturesShape);
    }

    private static string WithReason(string reason) => $$"""{"key":"SHIP-101","screensChanged":true,"screens":1,"clips":0,"pictures":1,"noClipsReason":"{{reason}}"}""";

    [Test]
    public void Parse_WhenAChaptersFeatureKeyIsLowerCaseWithSpaces_ShouldStoreItAsTheFeaturesListDoes()
    {
        var file = DemoChaptersFile.Parse(Json(Doc(
            """{"title":"A","startSeconds":0,"featureKey":" ship-101 "}""", features: """{"key":"ship-101","screensChanged":true,"screens":2,"clips":2,"pictures":0}""")));

        file.Chapters.Single().FeatureKey.ShouldBe("SHIP-101");
        file.Features!.Single().Key.ShouldBe("SHIP-101");
    }
}
