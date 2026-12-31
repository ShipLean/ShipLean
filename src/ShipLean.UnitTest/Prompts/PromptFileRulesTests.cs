using System.Text.Json;
using ShipLean.Application.Features.Prompts.Writes;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;

namespace ShipLean.UnitTest.Prompts;

[TestFixture]
public class PromptFileRulesTests
{
    private sealed record Invalid(string Name, string Why);

    private sealed record Names(IReadOnlyList<string> Valid, IReadOnlyList<Invalid> Invalid);

    private static Names Fixture()
        => JsonSerializer.Deserialize<Names>(
            File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "prompts", "prompt-file-names.json")),
            JsonSerializerOptions.Web)!;

    private static ApiException Refused(params PromptFile[] files) => Should.Throw<ApiException>(() => PromptFileRules.Check(files));

    [Test]
    public void Rules_WhenANameIsInTheFixture_ShouldMatchIt()
    {
        var names = Fixture();

        var refusedValid = names.Valid.Where(name => Record(name) is not null).ToList();
        var allowedInvalid = names.Invalid.Where(invalid => Record(invalid.Name)?.Field != "files[0]").Select(invalid => invalid.Why).ToList();

        names.Valid.ShouldNotBeEmpty();
        names.Invalid.ShouldNotBeEmpty();
        refusedValid.ShouldBeEmpty();
        allowedInvalid.ShouldBeEmpty();

        static ApiException? Record(string name)
        {
            try
            {
                PromptFileRules.Check([new PromptFile(name, "Text.")]);
                return null;
            }
            catch (ApiException error)
            {
                return error;
            }
        }
    }

    [Test]
    public void Rules_WhenANameIsWrong_ShouldSayHowToNameOne()
    {
        var error = Refused(new PromptFile("Recording clips", "Text."));

        error.Message.ShouldBe("Recording clips: use letters, digits, dots, dashes and underscores, with an extension, such as stage.py.");
    }

    [Test]
    public void Rules_WhenANameIsTakenIgnoringCase_ShouldRefuseTheSecond()
    {
        var error = Refused(new PromptFile("recording-clips.md", "One."), new PromptFile("Recording-Clips.md", "Two."));

        error.Message.ShouldBe("There is already a file called Recording-Clips.md.");
        error.Field.ShouldBe("files[1]");
    }

    [Test]
    public void Rules_WhenThereAreTooMany_ShouldRefuseTheList()
    {
        var files = Enumerable.Range(1, 21).Select(number => new PromptFile($"f{number}.md", "Text.")).ToArray();

        var error = Refused(files);
        var twenty = PromptFileRules.Check(files[..20]);

        error.Field.ShouldBe("files");
        twenty.Count.ShouldBe(20);
    }

    [Test]
    public void Rules_WhenAFileIsTooBig_ShouldNameItsPlace()
    {
        var error = Refused(new PromptFile("a.md", "Fine."), new PromptFile("b.md", new string('é', 32_769)));
        var exactly = PromptFileRules.Check([new PromptFile("b.md", new string('é', 32_768))]);

        error.Message.ShouldBe("b.md is at most 64 KB.");
        error.Field.ShouldBe("files[1]");
        exactly.Count.ShouldBe(1);
    }

    [TestCase(" \r\n ", "stage.py can't be empty.")]
    [TestCase("a\0b", "stage.py can't contain a NUL character.")]
    public void Rules_WhenTheTextIsBlankOrHasANul_ShouldRefuseIt(string text, string message)
    {
        var error = Refused(new PromptFile("stage.py", text));

        error.Message.ShouldBe(message);
        error.Field.ShouldBe("files[0]");
    }

    [Test]
    public void Rules_WhenLineEndsAreCrLf_ShouldStoreLf()
    {
        var files = PromptFileRules.Check([new PromptFile("stage.py", "a\r\nb\r\n")]);

        files.ShouldBe([new PromptFile("stage.py", "a\nb\n")]);
    }

    [Test]
    public void Rules_WhenAMarkdownFileLeavesASectionOpen_ShouldNameTheFile()
    {
        const string Open = "Intro\n<claude-code>\nOnly one.";

        var error = Refused(new PromptFile("Notes.MD", Open));
        var script = PromptFileRules.Check([new PromptFile("stage.py", Open)]);

        error.Message.ShouldBe("Notes.MD: Line 2: <claude-code> is never closed.");
        error.Field.ShouldBe("files[0]");
        script.Count.ShouldBe(1);
    }
}
