using System.Diagnostics;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;

namespace ShipLean.UnitTest.Agents.Automations;

[TestFixture]
public class ClosingStateTests
{
    private static readonly TransitionState Review = new(Guid.NewGuid(), WorkItemTypeId.Story, "Review", false, StateCategory.InProgress);

    [TestCase("Done.\n\n```shiplean-state\nReview\n```")]
    [TestCase("Done.\r\n\r\n```shiplean-state\r\nReview\r\n```\r\n\r\n  \r\n")]
    [TestCase("Done.\n````shiplean-state\n\n  Review  \n\n`````")]
    public void Parse_WhenTheBlockIsLast_ShouldNameTheStateAndDropTheBlock(string body)
    {
        ClosingState.Parse(body).ShouldBe(new ClosingState(ClosingStateKind.Named, "Review", "Done."));
    }

    [TestCase("```shiplean-state\nReview\n```\nOne more thing.")]
    [TestCase("```shiplean-state\nReview\n```\n\n```text\nlog\n```")]
    [TestCase("```shiplean-state\nReview")]
    [TestCase("```shiplean-state\nReview\n``")]
    [TestCase("```shiplean-state-other\nReview\n```")]
    [TestCase("    ```shiplean-state\n    Review\n    ```")]
    [TestCase("~~~shiplean-state\nReview\n~~~")]
    [TestCase("Just text.")]
    public void Parse_WhenTextFollowsTheBlock_ShouldBeNone(string body)
    {
        ClosingState.Parse(body).ShouldBe(new ClosingState(ClosingStateKind.None, null, body));
    }

    [TestCase("````md\n```shiplean-state\nReview\n```\n````")]
    [TestCase("```md\n```shiplean-state\nReview\n```\n```")]
    [TestCase("~~~\n```shiplean-state\nReview\n```\n~~~")]
    [TestCase("```\n```shiplean-state\nReview\n```")]
    [TestCase("````\n```\n```shiplean-state\nReview\n```")]
    public void Parse_WhenTheBlockIsInsideAnotherFence_ShouldBeNone(string body)
    {
        ClosingState.Parse(body).ShouldBe(new ClosingState(ClosingStateKind.None, null, body));
    }

    [TestCase("Done.\n```shiplean-state\nReview\nClosed\n```")]
    [TestCase("Done.\n```shiplean-state\n\n```")]
    [TestCase("Done.\n```shiplean-state\n\u0001\n```")]
    public void Parse_WhenTheBlockHasTwoLines_ShouldBeUnreadable(string body)
    {
        ClosingState.Parse(body).ShouldBe(new ClosingState(ClosingStateKind.Unreadable, null, "Done."));
    }

    [Test]
    public void Parse_WhenThereIsNoBody_ShouldBeNone()
    {
        ClosingState.Parse(null).ShouldBe(new ClosingState(ClosingStateKind.None, null, ""));
    }

    [Test]
    public void Parse_WhenTheNameIsOver100Characters_ShouldCutIt()
    {
        var result = ClosingState.Parse($"```shiplean-state\n{new string('a', 150)}\n```");

        result.Name.ShouldBe(new string('a', 100));
    }

    [Test]
    public void Parse_WhenTheCutWouldSplitASurrogatePair_ShouldDropThePair()
    {
        var result = ClosingState.Parse($"```shiplean-state\n{new string('a', 99)}\U0001F600b\n```");

        result.Name.ShouldBe(new string('a', 99));
    }

    [Test]
    public void Parse_WhenTheNameHasControlCharacters_ShouldRemoveThem()
    {
        ClosingState.Parse("```shiplean-state\nRe\u0007vi\u001bew\n```").Name.ShouldBe("Review");
    }

    [Test]
    public void Parse_WhenTheBodyIs64KbOfBackticks_ShouldFinish()
    {
        var oneLine = new string('`', 64 * 1024);
        var manyLines = string.Concat(Enumerable.Repeat("```\n", 16 * 1024));
        var watch = Stopwatch.StartNew();

        var results = new[] { ClosingState.Parse(oneLine).Kind, ClosingState.Parse(manyLines).Kind };

        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(1));
        results.ShouldBe([ClosingStateKind.None, ClosingStateKind.None]);
    }

    [Test]
    public void Match_WhenCaseAndOuterSpacesDiffer_ShouldFindTheState()
    {
        ClosingState.Match("  rEVIEW ", [Review], WorkItemTypeId.Story).ShouldBe(Review);
    }

    [Test]
    public void Match_WhenTheStateIsArchivedOrOfAnotherType_ShouldNotMatch()
    {
        ClosingState.Match("Review", [Review with { Archived = true }], WorkItemTypeId.Story).ShouldBeNull();
        ClosingState.Match("Review", [Review], WorkItemTypeId.Bug).ShouldBeNull();
    }

    [Test]
    public void Match_WhenTheStateIsInTheRemovedCategory_ShouldNotMatch()
    {
        ClosingState.Match("Review", [Review with { Category = StateCategory.Removed }], WorkItemTypeId.Story).ShouldBeNull();
    }

    [Test]
    public void Allowed_WhenStatesAreArchivedRemovedOrOfAnotherType_ShouldKeepTheRestInOrder()
    {
        var closed = Review with { Id = Guid.NewGuid(), Name = "Closed", Category = StateCategory.Completed };
        var archived = Review with { Id = Guid.NewGuid(), Archived = true };
        var removed = Review with { Id = Guid.NewGuid(), Name = "Removed", Category = StateCategory.Removed };
        var bug = Review with { Id = Guid.NewGuid(), Type = WorkItemTypeId.Bug };

        ClosingState.Allowed([closed, archived, removed, bug, Review], WorkItemTypeId.Story).ShouldBe([closed, Review]);
    }

    [Test]
    public void Parse_WhenTheNameHasInvisibleCharacters_ShouldRemoveThem()
    {
        ClosingState.Parse("```shiplean-state\n\u202eRe\u200bvi\u2028e\u2029w\U000E0041\u200f\n```").Name.ShouldBe("Review");
    }

    [Test]
    public void Match_WhenTheStateNameHasAnEmojiJoiner_ShouldFindIt()
    {
        var state = Review with { Name = "Pairing \U0001F469\u200D\U0001F4BB" };
        var parsed = ClosingState.Parse($"```shiplean-state\n{state.Name}\n```");

        ClosingState.Match(parsed.Name!, [state], WorkItemTypeId.Story).ShouldBe(state);
    }

    [Test]
    public void Match_WhenTheStateNameIsOver100Characters_ShouldFindIt()
    {
        var state = Review with { Name = new string('a', 150) };
        var parsed = ClosingState.Parse($"```shiplean-state\n{state.Name}\n```");

        ClosingState.Match(parsed.Name!, [state], WorkItemTypeId.Story).ShouldBe(state);
    }

    [Test]
    public void Match_WhenTwoStatesShareTheFirst100Characters_ShouldNotMatch()
    {
        var one = Review with { Name = new string('a', 100) + "one" };
        var two = Review with { Id = Guid.NewGuid(), Name = new string('a', 100) + "two" };

        ClosingState.Match(one.Name, [one, two], WorkItemTypeId.Story).ShouldBeNull();
    }

    [Test]
    public void Guidance_WhenAStateNameHasAQuote_ShouldEscapeIt()
    {
        var result = ClosingState.Guidance("Story", ["Say \"done\"", "Line\nbreak", "Prêt"]);

        result.ShouldContain("""["Say \"done\"","Line\nbreak","Prêt"]""");
        result.ShouldContain("```shiplean-state");
        result.ShouldContain("MCP");
    }

    [Test]
    public void Guidance_WhenEchoedAsTheFinalMessage_ShouldNotNameAState()
    {
        ClosingState.Parse(ClosingState.Guidance("Story", ["Review"])).Kind.ShouldBe(ClosingStateKind.None);
    }
}
