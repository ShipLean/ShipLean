using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ShipLean.Contracts.Prompts;
using ShipLean.UnitTest.Dtos.Projects;

namespace ShipLean.UnitTest.Dtos.Prompts;

// C1: the pinned prompts fixtures survive a round trip through their DTOs, and obey the page's rules.
[TestFixture]
public class PromptsDtoPinnedTests
{
    private static JsonNode Read(string file) => ProjectDtoFixture.Read("prompts", file);

    [Test]
    public void Page_WhenRoundTripped_ShouldMatchTheFixture()
    {
        ProjectDtoFixture.SurvivesRoundTrip<PromptsPageDto>(Read("prompts-page.json")).ShouldBeTrue();
    }

    // C4: the fields inside the file shapes and every value of their enums, which the empty lists of prompts-page.json leave out.
    [Test]
    public void Page_WhenFilesAreFilled_ShouldMatchTheFixture()
    {
        var document = Read("prompts-page-files.json");

        var prompt = document["stages"]![0]!["prompts"]![0]!;

        ProjectDtoFixture.SurvivesRoundTrip<PromptsPageDto>(document).ShouldBeTrue();
        prompt["yourFileChanges"]!.AsArray().Select(change => change!["change"]!.GetValue<string>()).Order()
            .ShouldBe(["added", "changed", "removed"]);
        prompt["update"]!["fileChanges"]!.AsArray().Select(change => change!["needsYou"]?.GetValue<string>())
            .ShouldBe([null, "bothChanged", "youRemoved", "builtInRemoved"]);
    }

    [Test]
    public void History_WhenRoundTripped_ShouldMatchTheFixture()
    {
        ProjectDtoFixture.SurvivesRoundTrip<PromptHistoryDto>(Read("prompt-history.json")).ShouldBeTrue();
    }

    [Test]
    public void Assembled_WhenRoundTripped_ShouldMatchTheFixture()
    {
        ProjectDtoFixture.SurvivesRoundTrip<PromptAssembledDto>(Read("prompt-assembled.json")).ShouldBeTrue();
    }

    [Test]
    public void Saved_WhenRoundTripped_ShouldMatchTheFixture()
    {
        ProjectDtoFixture.SurvivesRoundTrip<PromptSavedDto>(Read("prompt-saved.json")).ShouldBeTrue();
    }

    [Test]
    public void Mark_WhenRoundTripped_ShouldMatchTheFixture()
    {
        ProjectDtoFixture.SurvivesRoundTrip<PromptMarkDto>(Read("prompt-mark.json")).ShouldBeTrue();
    }

    [Test]
    public void Page_WhenFixture_ShouldCountCustomsAndCarryUpdateOnlyWhenBuiltInUpdated()
    {
        var page = Read("prompts-page.json");
        var prompts = page["stages"]!.AsArray().SelectMany(stage => stage!["prompts"]!.AsArray()).Select(prompt => prompt!).ToList();

        prompts.Count.ShouldBe(13);
        page["stages"]!.AsArray().Count.ShouldBe(8);
        page["customCount"]!.GetValue<int>().ShouldBe(
            prompts.Count(prompt => prompt["status"]!.GetValue<string>() is "custom" or "builtInUpdated"));
        foreach (var prompt in prompts)
        {
            var status = prompt["status"]!.GetValue<string>();
            (prompt["update"] is not null).ShouldBe(status == "builtInUpdated", prompt["key"]!.GetValue<string>());
            if (status == "builtIn")
            {
                prompt["custom"].ShouldBeNull();
            }

            if (status == "builtInUpdated")
            {
                prompt["custom"]!["waiting"]!["patch"]!.GetValue<string>().ShouldBe(prompt["update"]!["patch"]!.GetValue<string>());
            }
        }

        prompts.Count(prompt => prompt["sectionErrors"]!.GetValue<int>() > 0).ShouldBe(1);
    }

    // SHIP-2444: the save rules the editor reads; a rule change in PromptTextRules changes this pin.
    [Test]
    public void Page_WhenFixture_ShouldCarryTheSaveRules()
    {
        var rules = Read("prompts-page.json")["rules"]!;

        rules["maxNoteLength"]!.GetValue<int>().ShouldBe(200);
        rules["noteRequired"]!.GetValue<bool>().ShouldBeFalse();
        rules["maxTextBytes"]!.GetValue<int>().ShouldBe(65_536);
        rules["maxFiles"]!.GetValue<int>().ShouldBe(20);
        rules["maxFileBytes"]!.GetValue<int>().ShouldBe(65_536);
        rules["maxFileNameLength"]!.GetValue<int>().ShouldBe(80);
    }

    // C4: a prompt from before files reads as having none.
    [Test]
    public void Page_WhenFixture_ShouldCarryTheFileFieldsAsEmpty()
    {
        var prompts = Read("prompts-page.json")["stages"]!.AsArray().SelectMany(stage => stage!["prompts"]!.AsArray()).Select(prompt => prompt!.AsObject()).ToList();

        prompts.ShouldAllBe(prompt => prompt["builtInFiles"]!.AsArray().Count == 0 && prompt["yourFileChanges"]!.AsArray().Count == 0);
        prompts.ShouldAllBe(prompt => prompt.ContainsKey("inUseRef") && prompt.ContainsKey("builtInRef"));
        var customs = prompts.Where(prompt => prompt["custom"] is not null).Select(prompt => prompt["custom"]!).ToList();
        customs.ShouldNotBeEmpty();
        customs.ShouldAllBe(custom => custom["files"]!.AsArray().Count == 0 && custom["baseFiles"]!.AsArray().Count == 0);
        var updates = prompts.Where(prompt => prompt["update"] is not null).Select(prompt => prompt["update"]!.AsObject()).ToList();
        updates.ShouldNotBeEmpty();
        updates.ShouldAllBe(update => update["fileChanges"]!.AsArray().Count == 0 && update["mergedFiles"]!.AsArray().Count == 0
            && update["textAppliesCleanly"]!.GetValue<bool>() == update["appliesCleanly"]!.GetValue<bool>() && update.ContainsKey("mergedProblem"));
    }

    [Test]
    public void History_WhenFixture_ShouldSayNoFiles()
    {
        var versions = Read("prompt-history.json")["versions"]!.AsArray().Select(version => version!).ToList();

        versions.ShouldAllBe(version => version["files"]!.AsArray().Count == 0 && version["filesLabel"]!.GetValue<string>() == "no files");
    }

    // C1: the names both the server's and the editor's checks run.
    [Test]
    public void FileNames_WhenFixture_ShouldAgreeWithTheNameRule()
    {
        var names = Read("prompt-file-names.json");
        var rule = new Regex(@"^[A-Za-z0-9][A-Za-z0-9._-]*\.[A-Za-z0-9]+\z");
        Func<string, bool> allowed = name => name.Length <= 80 && rule.IsMatch(name);

        var valid = names["valid"]!.AsArray().Select(name => name!.GetValue<string>()).ToList();
        var invalid = names["invalid"]!.AsArray().Select(entry => entry!).ToList();

        valid.ShouldNotBeEmpty();
        valid.ShouldAllBe(name => allowed(name));
        invalid.ShouldNotBeEmpty();
        invalid.ShouldAllBe(entry => !allowed(entry["name"]!.GetValue<string>()) && entry["why"]!.GetValue<string>().Length > 0);
    }

    [Test]
    public void Page_WhenFixture_ShouldTakeEveryPatchFromThePatchCases()
    {
        var cases = Read("prompt-patches.json")["cases"]!.AsArray().Select(c => c!["patch"]!.GetValue<string>()).ToHashSet();
        var prompts = Read("prompts-page.json")["stages"]!.AsArray().SelectMany(stage => stage!["prompts"]!.AsArray()).Select(prompt => prompt!);

        foreach (var prompt in prompts)
        {
            if (prompt["yourChangesPatch"] is { } yours)
            {
                cases.ShouldContain(yours.GetValue<string>());
            }

            if (prompt["update"] is { } update)
            {
                cases.ShouldContain(update["patch"]!.GetValue<string>());
            }
        }
    }
}
