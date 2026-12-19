using ShipLean.Application.Features.DesignReview.Agent;
using ShipLean.Contracts.DesignReview;

namespace ShipLean.UnitTest.DesignReview;

public class DesignReplyParserTests
{
    private const string Id1 = "11111111-1111-1111-1111-111111111111";
    private const string Id2 = "22222222-2222-2222-2222-222222222222";

    private static string Block(string json) => $"Done, I changed the card.\n\n```shiplean-design-reply\n{json}\n```\n";

    [Test]
    public void TryParse_WithOneBlock_ShouldReadEveryReply()
    {
        var text = Block($$"""{"replies":[{"comment":"{{Id1}}","changed":true,"reply":" Made it say Project. "},{"comment":"{{Id2}}","changed":false,"reply":"Which colour?"}],"summary":"One change"}""");

        DesignReplyParser.TryParse(text, out var reply, out var failure).ShouldBeTrue(failure);

        reply.Replies.ShouldBe([new DesignAgentReplyItem(Guid.Parse(Id1), true, "Made it say Project."), new DesignAgentReplyItem(Guid.Parse(Id2), false, "Which colour?")]);
        reply.Summary.ShouldBe("One change");
    }

    [Test]
    public void TryParse_WithNoReplies_ShouldBeValid()
    {
        DesignReplyParser.TryParse(Block("""{"replies":[]}"""), out var reply, out _).ShouldBeTrue();

        reply.Replies.ShouldBeEmpty();
    }

    [Test]
    public void TryParse_WithoutABlock_ShouldFailNamingTheTag()
    {
        DesignReplyParser.TryParse("All done, nothing to report.", out var reply, out var failure).ShouldBeFalse();

        reply.ShouldBeNull();
        failure.ShouldContain("shiplean-design-reply");
    }

    [Test]
    public void TryParse_WithTwoBlocks_ShouldFail()
    {
        var one = Block($$"""{"replies":[{"comment":"{{Id1}}","changed":true,"reply":"Done"}]}""");

        DesignReplyParser.TryParse(one + one, out _, out var failure).ShouldBeFalse();

        failure.ShouldContain("2 shiplean-design-reply blocks");
    }

    [Test]
    public void TryParse_WithInvalidJson_ShouldFail()
    {
        DesignReplyParser.TryParse(Block("""{"replies":[{"comment":"""), out _, out var failure).ShouldBeFalse();

        failure.ShouldContain("not valid JSON");
    }

    [Test]
    public void TryParse_WithACommentThatIsNotAnId_ShouldFail()
    {
        DesignReplyParser.TryParse(Block("""{"replies":[{"comment":"the card","changed":true,"reply":"Done"}]}"""), out _, out var failure).ShouldBeFalse();

        failure.ShouldContain("not valid JSON");
    }

    [Test]
    public void TryParse_WithAnOverLongReply_ShouldFailAndNotCut()
    {
        var long_ = new string('x', DesignReviewLimits.CommentBody + 1);

        DesignReplyParser.TryParse(Block($$"""{"replies":[{"comment":"{{Id1}}","changed":true,"reply":"{{long_}}"}]}"""), out var reply, out var failure).ShouldBeFalse();

        reply.ShouldBeNull();
        failure.ShouldContain("past the 10000 limit");
    }

    [Test]
    public void TryParse_WithAReplyAtTheLimit_ShouldKeepItWhole()
    {
        var exact = new string('x', DesignReviewLimits.CommentBody);

        DesignReplyParser.TryParse(Block($$"""{"replies":[{"comment":"{{Id1}}","changed":false,"reply":"{{exact}}"}]}"""), out var reply, out _).ShouldBeTrue();

        reply.Replies[0].Reply.Length.ShouldBe(DesignReviewLimits.CommentBody);
    }

    [TestCase("""{"replies":[{"comment":"11111111-1111-1111-1111-111111111111","reply":"Done"}]}""", "changed")]
    [TestCase("""{"replies":[{"comment":"11111111-1111-1111-1111-111111111111","changed":true,"reply":"  "}]}""", "needs a reply")]
    [TestCase("""{"summary":"x"}""", "replies list")]
    [TestCase("""{"replies":[{"comment":"11111111-1111-1111-1111-111111111111","changed":true,"reply":"a"},{"comment":"11111111-1111-1111-1111-111111111111","changed":true,"reply":"b"}]}""", "second time")]
    public void TryParse_WithAnIncompleteReply_ShouldFailSayingWhat(string json, string expected)
    {
        DesignReplyParser.TryParse(Block(json), out _, out var failure).ShouldBeFalse();

        failure.ShouldContain(expected);
    }

    [Test]
    public void TryParse_WithABlockQuotedInsideAnother_ShouldNotCountIt()
    {
        var text = "````text\n```shiplean-design-reply\n{\"replies\":[]}\n```\n````\n";

        DesignReplyParser.TryParse(text, out _, out var failure).ShouldBeFalse();

        failure.ShouldContain("without a shiplean-design-reply block");
    }
}
