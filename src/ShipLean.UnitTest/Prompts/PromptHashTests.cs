using ShipLean.Contracts.Prompts;

namespace ShipLean.UnitTest.Prompts;

[TestFixture]
public class PromptHashTests
{
    [Test]
    public void Of_WhenCrLf_ShouldEqualLf()
    {
        PromptHash.Of("one\r\ntwo\r\n").ShouldBe(PromptHash.Of("one\ntwo\n"));
    }

    [Test]
    public void Of_ShouldBeLowercaseHex64()
    {
        PromptHash.Of("anything").ShouldMatch("^[0-9a-f]{64}$");
    }

    [Test]
    public void Of_WhenThereAreNoFiles_ShouldEqualTheTextHash()
    {
        PromptHash.Of("one\ntwo\n", []).ShouldBe(PromptHash.Of("one\ntwo\n"));
    }

    [Test]
    public void Of_WhenAFileChanges_ShouldChange()
    {
        var before = PromptHash.Of("text", [new PromptFile("a.md", "one")]);

        PromptHash.Of("text", [new PromptFile("a.md", "two")]).ShouldNotBe(before);
        before.ShouldNotBe(PromptHash.Of("text"));
    }

    [Test]
    public void Of_WhenAFileIsRenamed_ShouldChange()
    {
        var before = PromptHash.Of("text", [new PromptFile("a.md", "one")]);

        PromptHash.Of("text", [new PromptFile("b.md", "one")]).ShouldNotBe(before);
    }

    // C3: the SHA-256 of the JSON array, so a stored hash stays the same from release to release.
    [Test]
    public void Of_WhenThereAreFiles_ShouldHashTheJsonArrayWithLfLineEnds()
    {
        PromptHash.Of("text\r\n", [new PromptFile("a.md", "one\r\n")]).ShouldBe(PromptHash.Of("""["text\n","a.md","one\n"]"""));
    }
}
