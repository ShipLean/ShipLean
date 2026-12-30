using ShipLean.Contracts.Prompts;

namespace ShipLean.UnitTest.Prompts;

[TestFixture]
public class PromptVersionRefTests
{
    [TestCase("v4", 4, null, "v4")]
    [TestCase("4", 4, null, "v4")]
    [TestCase("v12", 12, null, "v12")]
    [TestCase("built-in", null, null, "built-in")]
    [TestCase("built-in@1a2b3c4d", null, "1a2b3c4d", "built-in@1a2b3c4d")]
    public void TryParse_WhenAVersionName_ShouldReadItAndWriteIt(string text, int? version, string? builtIn, string written)
    {
        PromptVersionRef.TryParse(text, out var reference).ShouldBeTrue();

        reference.ShouldNotBeNull();
        reference.Version.ShouldBe(version);
        reference.BuiltIn.ShouldBe(builtIn);
        reference.ToString().ShouldBe(written);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("v")]
    [TestCase("v0")]
    [TestCase("0")]
    [TestCase("-4")]
    [TestCase("V4")]
    [TestCase("v4\n")]
    [TestCase("v99999999999")]
    [TestCase("Built-in")]
    [TestCase("built-in@")]
    [TestCase("built-in@1a2b3c4")]
    [TestCase("built-in@1a2b3c4d5")]
    [TestCase("built-in@1A2B3C4D")]
    [TestCase("built-in@1a2b3c4g")]
    public void TryParse_WhenNotAVersionName_ShouldRefuse(string? text)
    {
        PromptVersionRef.TryParse(text, out var reference).ShouldBeFalse();
        reference.ShouldBeNull();
    }

    [Test]
    public void OfBuiltIn_WhenGivenAHash_ShouldWriteItsFirstEightCharacters()
    {
        var reference = PromptVersionRef.OfBuiltIn(PromptHash.Of("text"));

        reference.ToString().ShouldBe($"built-in@{PromptHash.Of("text")[..8]}");
    }

    [Test]
    public void OfVersion_WhenGivenANumber_ShouldWriteVAndTheNumber()
    {
        PromptVersionRef.OfVersion(4).ToString().ShouldBe("v4");
    }
}
