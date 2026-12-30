using ShipLean.Application.Features.Prompts.Files;
using ShipLean.Contracts.Prompts;

namespace ShipLean.UnitTest.Prompts;

[TestFixture]
public class PromptFileDiffTests
{
    [Test]
    public void Changes_WhenFilesAreAddedChangedAndRemoved_ShouldListTheNewOrderThenTheRemoved()
    {
        PromptFile[] from = [new("gone.md", "x\ny\n"), new("a.md", "one\n")];
        PromptFile[] to = [new("new.md", "n\nm\n"), new("a.md", "two\n")];

        var changes = PromptFileDiff.Changes(from, to);

        changes.ShouldBe(
        [
            new PromptFileChangeDto("new.md", PromptFileChange.Added, "@@ -0,0 +1,2 @@\n+n\n+m\n", 2, 0),
            new PromptFileChangeDto("a.md", PromptFileChange.Changed, "@@ -1 +1 @@\n-one\n+two\n", 1, 1),
            new PromptFileChangeDto("gone.md", PromptFileChange.Removed, "@@ -1,2 +0,0 @@\n-x\n-y\n", 0, 2),
        ]);
    }

    [Test]
    public void Changes_WhenOnlyCapitalsChanged_ShouldBeChangedWithNoPatch()
    {
        var changes = PromptFileDiff.Changes([new("stage.py", "a\n")], [new("Stage.py", "a\n")]);

        changes.ShouldBe([new PromptFileChangeDto("Stage.py", PromptFileChange.Changed, "", 0, 0)]);
    }

    [Test]
    public void Changes_WhenAFileIsRenamed_ShouldBeRemovedAndAdded()
    {
        var changes = PromptFileDiff.Changes([new("old.md", "a\n")], [new("new.md", "a\n")]);

        changes.Select(change => (change.Name, change.Change))
            .ShouldBe([("new.md", PromptFileChange.Added), ("old.md", PromptFileChange.Removed)]);
    }

    [Test]
    public void Changes_WhenNothingChanged_ShouldBeEmpty()
    {
        var changes = PromptFileDiff.Changes([new("a.md", "a\n"), new("b.md", "b\n")], [new("b.md", "b\n"), new("a.md", "a\n")]);

        changes.ShouldBeEmpty();
    }

    [Test]
    public void Label_WhenOneFileWasAdded_ShouldNameIt()
    {
        PromptFileDiff.Label([], [new("stage.py", "a")]).ShouldBe("stage.py added");
    }

    [Test]
    public void Label_WhenTwoChanged_ShouldNameBoth()
    {
        var label = PromptFileDiff.Label([new("a.md", "a"), new("b.md", "b")], [new("a.md", "z")]);

        label.ShouldBe("a.md changed, b.md removed");
    }

    [Test]
    public void Label_WhenThreeChanged_ShouldCountTheRest()
    {
        var label = PromptFileDiff.Label([], [new("stage.py", "a"), new("scenes.md", "a"), new("c.md", "a")]);

        label.ShouldBe("stage.py added, scenes.md added, 1 more");
    }

    [Test]
    public void Label_WhenThereAreNoFiles_ShouldSaySo()
    {
        PromptFileDiff.Label([], []).ShouldBe("no files");
    }

    [Test]
    public void Label_WhenTheLastFileWasRemoved_ShouldNameIt()
    {
        PromptFileDiff.Label([new("a.md", "a")], []).ShouldBe("a.md removed");
    }

    [Test]
    public void Label_WhenNothingChanged_ShouldBeEmpty()
    {
        PromptFileDiff.Label([new("a.md", "a")], [new("a.md", "a")]).ShouldBeEmpty();
    }
}
