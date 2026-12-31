using ShipLean.Application.Features.Prompts.Files;
using ShipLean.Contracts.Prompts;

namespace ShipLean.UnitTest.Prompts;

[TestFixture]
public class PromptFilesBlockTests
{
    private static readonly PromptFile[] Files =
    [
        new("recording-clips.md", new string('a', 4198)),
        new("stage.py", new string('a', 12595)),
    ];

    private const string AgentFile = "Both.\n<cursor>\nCursor only.\n</cursor>\n<claude-code>\nClaude only.\n</claude-code>\n";

    [Test]
    public void List_WhenThereIsAnItem_ShouldNameIt()
    {
        var block = PromptFilesBlock.List("SHIP", PromptKey.SprintDemo, PromptVersionRef.OfVersion(4), "SHIP-12", null, Files);

        block.ShouldBe(
            "## Files\n\n" +
            "Open a file at the step that needs it, with the `prompt_file` tool of the ShipLean MCP server: " +
            "project `SHIP`, prompt `sprintDemo`, version `v4`, item `SHIP-12` and the file's name.\n\n" +
            "- `recording-clips.md` (4.1 KB)\n" +
            "- `stage.py` (12.3 KB)\n\n" +
            "If the tool is missing or fails, stop and say so. Don't go on without the file.");
    }

    [Test]
    public void List_WhenAFileHoldsNonAsciiText_ShouldCountUtf8Bytes()
    {
        var block = PromptFilesBlock.List("SHIP", PromptKey.Work, PromptVersionRef.OfVersion(1), null, null,
            [new("notes.md", string.Concat(Enumerable.Repeat("é–", 1000)))]);

        block.ShouldContain("- `notes.md` (4.9 KB)\n");
    }

    [Test]
    public void List_WhenThereIsNoProject_ShouldLeaveItOut()
    {
        var block = PromptFilesBlock.List(null, PromptKey.Work, PromptVersionRef.OfBuiltIn("0123456789abcdef"), null, null, Files);

        block.ShouldContain("ShipLean MCP server: prompt `work`, version `built-in@01234567` and the file's name.");
    }

    [Test]
    public void List_WhenThereAreNoFiles_ShouldBeEmpty()
    {
        var list = PromptFilesBlock.List("SHIP", PromptKey.Work, PromptVersionRef.OfVersion(1), null, null, []);

        list.ShouldBeEmpty();
        PromptFilesBlock.Inline([], "other").ShouldBeEmpty();
    }

    [Test]
    public void List_WhenServedForANamedAgent_ShouldNameIt()
    {
        var block = PromptFilesBlock.List("SHIP", PromptKey.Work, PromptVersionRef.OfVersion(2), null, "other", Files);

        block.ShouldContain("version `v2`, agent `other` and the file's name.");
    }

    [Test]
    public void Inline_WhenThereAreFiles_ShouldPutEachUnderItsName()
    {
        var block = PromptFilesBlock.Inline([new("a.md", "One.\n"), new("b.py", "two()")], "other");

        block.ShouldBe(
            "## Files\n\nThe files this prompt names. Where a step says to read one, read it here.\n\n" +
            "### a.md\n\n```\nOne.\n```\n\n" +
            "### b.py\n\n```\ntwo()\n```");
    }

    [Test]
    public void Inline_WhenAFileHoldsAFence_ShouldUseALongerOne()
    {
        var block = PromptFilesBlock.Inline([new("a.md", "````\ncode\n````")], "other");

        block.ShouldContain("### a.md\n\n`````\n````\ncode\n````\n`````");
    }

    [Test]
    public void Inline_WhenAMarkdownFileHasAgentSections_ShouldKeepOnlyTheAgents()
    {
        var block = PromptFilesBlock.Inline([new("a.MD", AgentFile)], PromptAgents.Cursor);

        block.ShouldContain("```\nBoth.\nCursor only.\n```");
    }

    [Test]
    public void Inline_WhenAPythonFileHoldsATag_ShouldKeepIt()
    {
        var block = PromptFilesBlock.Inline([new("stage.py", AgentFile)], PromptAgents.Cursor);

        block.ShouldContain($"```\n{AgentFile}```");
    }

    [Test]
    public void Inline_WhenAFileHoldsDoubleBraces_ShouldKeepThem()
    {
        var block = PromptFilesBlock.Inline([new("a.md", "Use {{logo_block}} here.")], "other");

        block.ShouldContain("Use {{logo_block}} here.");
    }

    [Test]
    public void WithFiles_WhenThereAreNoFiles_ShouldReturnTheTextUnchanged()
    {
        var prompt = Resolved(PromptFilesBlock.Inline([], "other"));

        prompt.WithFiles("Text.\n\n").ShouldBe("Text.\n\n");
    }

    [Test]
    public void WithFiles_WhenThereAreFiles_ShouldAddThemAfterOneBlankLine()
    {
        var prompt = Resolved(PromptFilesBlock.List("SHIP", PromptKey.Work, PromptVersionRef.OfVersion(1), null, null, Files));

        prompt.WithFiles("Text.\n").ShouldStartWith("Text.\n\n## Files\n\nOpen a file");
    }

    private static ResolvedPrompt Resolved(string filesBlock) => new(PromptKey.Work, "Text.", 1, "other", "hash", filesBlock);
}
