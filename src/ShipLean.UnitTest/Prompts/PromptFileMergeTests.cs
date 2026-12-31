using ShipLean.Application.Features.Prompts.Updates;
using ShipLean.Contracts.Prompts;

namespace ShipLean.UnitTest.Prompts;

[TestFixture]
public class PromptFileMergeTests
{
    private const string Text = "one\ntwo\nthree\n";

    private static readonly PromptFile Old = new("clips.md", Text);
    private static readonly PromptFile Mine = new("clips.md", "one\ntwo\nmine\n");
    private static readonly PromptFile Theirs = new("clips.md", "theirs\ntwo\nthree\n");

    private static PromptFile[] Some(PromptFile? file) => file is null ? [] : [file];

    private static PromptFileMergeResult Merge(PromptFile? original, PromptFile? mine, PromptFile? theirs)
        => PromptFileMerge.Merge(Some(original), Some(mine), Some(theirs));

    [Test]
    public void Merge_WhenYoursEqualsTheNewBuiltIn_ShouldTakeIt()
    {
        var result = Merge(Old, Theirs, Theirs);

        result.Files.ShouldBe([Theirs]);
        result.Clean.ShouldBeTrue();
        result.FileChanges.ShouldHaveSingleItem().NeedsYou.ShouldBeNull();
    }

    [Test]
    public void Merge_WhenTheBuiltInDidNotChangeIt_ShouldKeepYours()
    {
        var result = Merge(Old, Mine, Old);

        result.Files.ShouldBe([Mine]);
        result.Clean.ShouldBeTrue();
        result.FileChanges.ShouldBeEmpty();
    }

    [Test]
    public void Merge_WhenYouRemovedItAndTheBuiltInDidNotChangeIt_ShouldLeaveItOut()
    {
        var result = Merge(Old, null, Old);

        result.Files.ShouldBeEmpty();
        result.Clean.ShouldBeTrue();
    }

    [Test]
    public void Merge_WhenYouDidNotChangeIt_ShouldTakeTheBuiltIns()
    {
        var result = Merge(Old, Old, Theirs);

        result.Files.ShouldBe([Theirs]);
        result.Clean.ShouldBeTrue();
        var change = result.FileChanges.ShouldHaveSingleItem();
        change.Change.ShouldBe(PromptFileChange.Changed);
        (change.Added, change.Removed).ShouldBe((1, 1));
    }

    [Test]
    public void Merge_WhenTheBuiltInRemovedOneYouDidNotChange_ShouldRemoveIt()
    {
        var result = Merge(Old, Old, null);

        result.Files.ShouldBeEmpty();
        result.Clean.ShouldBeTrue();
        result.FileChanges.ShouldHaveSingleItem().Change.ShouldBe(PromptFileChange.Removed);
    }

    [Test]
    public void Merge_WhenTheBuiltInAddedOne_ShouldAddItAfterYours()
    {
        var own = new PromptFile("own.md", "Mine.\n");
        var first = new PromptFile("z.md", "Z.\n");
        var second = new PromptFile("a.md", "A.\n");

        var result = PromptFileMerge.Merge([], [own], [first, second]);

        result.Files.ShouldBe([own, first, second]);
        result.Clean.ShouldBeTrue();
        result.FileChanges.Select(change => (change.Name, change.Change)).ShouldBe([("z.md", PromptFileChange.Added), ("a.md", PromptFileChange.Added)]);
    }

    [Test]
    public void Merge_WhenBothChangedDifferentLines_ShouldMergeCleanly()
    {
        var result = Merge(Old, Mine, Theirs);

        result.Files.ShouldBe([new PromptFile("clips.md", "theirs\ntwo\nmine\n")]);
        result.Clean.ShouldBeTrue();
    }

    [Test]
    public void Merge_WhenBothChangedTheSameLine_ShouldNeedYou()
    {
        var result = Merge(Old, Mine, Old with { Text = "one\ntwo\ntheirs\n" });

        result.Files.ShouldHaveSingleItem().Text.ShouldBe("one\ntwo\n<<<<<<< yours\nmine\n=======\ntheirs\n>>>>>>> built-in\n");
        result.Clean.ShouldBeFalse();
        result.FileChanges.ShouldHaveSingleItem().NeedsYou.ShouldBe(PromptFileNeedsYou.BothChanged);
    }

    [Test]
    public void Merge_WhenBothAddedItDifferently_ShouldNeedYou()
    {
        var result = Merge(null, Mine, Theirs);

        result.Clean.ShouldBeFalse();
        result.Files.ShouldHaveSingleItem().Text.ShouldStartWith("<<<<<<< yours\n");
        result.FileChanges.ShouldHaveSingleItem().NeedsYou.ShouldBe(PromptFileNeedsYou.BothChanged);
    }

    [Test]
    public void Merge_WhenYouRemovedItAndTheBuiltInChangedIt_ShouldBringItBack()
    {
        var result = Merge(Old, null, Theirs);

        result.Files.ShouldBe([Theirs]);
        result.Clean.ShouldBeFalse();
        result.FileChanges.ShouldHaveSingleItem().NeedsYou.ShouldBe(PromptFileNeedsYou.YouRemoved);
    }

    [Test]
    public void Merge_WhenTheBuiltInRemovedOneYouChanged_ShouldKeepYours()
    {
        var result = Merge(Old, Mine, null);

        result.Files.ShouldBe([Mine]);
        result.Clean.ShouldBeFalse();
        result.FileChanges.ShouldHaveSingleItem().NeedsYou.ShouldBe(PromptFileNeedsYou.BuiltInRemoved);
    }

    [Test]
    public void Merge_WhenOnlyCapitalsDiffer_ShouldBeOneFile()
    {
        var added = PromptFileMerge.Merge([], [new PromptFile("Clips.md", Text)], [Old]);
        var renamed = PromptFileMerge.Merge([Old], [Old with { Name = "Clips.md" }], [Theirs]);

        added.Files.ShouldBe([new PromptFile("Clips.md", Text)]);
        added.Clean.ShouldBeTrue();
        renamed.Files.ShouldBe([Theirs with { Name = "Clips.md" }]);
        renamed.Clean.ShouldBeTrue();
    }

    [Test]
    public void Merge_WhenItGivesTooManyFiles_ShouldHaveAProblem()
    {
        var mine = Enumerable.Range(1, 20).Select(number => new PromptFile($"own-{number}.md", "Mine.\n")).ToList();

        var result = PromptFileMerge.Merge([], mine, [Theirs]);

        result.Problem.ShouldBe("A prompt has at most 20 files.");
        result.Files.Count.ShouldBe(21);
    }

    [Test]
    public void Merge_WhenAMergedFileIsOverTheLimit_ShouldHaveAProblem()
    {
        var middle = "a\nb\nc\n";
        var original = new PromptFile("stage.py", middle);
        var mine = original with { Text = new string('x', 40_000) + "\n" + middle };
        var theirs = original with { Text = middle + new string('y', 40_000) + "\n" };

        var result = Merge(original, mine, theirs);

        result.Problem.ShouldBe("stage.py is at most 64 KB.");
        result.Files.ShouldHaveSingleItem().Text.Length.ShouldBeGreaterThan(80_000);
    }

    [Test]
    public void Merge_WhenAMergedSectionIsBroken_ShouldHaveAProblem()
    {
        var original = new PromptFile("clips.md", "a\nb\nc\n");
        var mine = original with { Text = "<cursor>\na\nb\nc\n" };
        var theirs = original with { Text = "a\nb\nc\nd\n" };

        var result = Merge(original, mine, theirs);

        result.Problem.ShouldBe("clips.md: Line 1: <cursor> is never closed.");
        result.Files.ShouldHaveSingleItem().Text.ShouldBe("<cursor>\na\nb\nc\nd\n");
    }
}
