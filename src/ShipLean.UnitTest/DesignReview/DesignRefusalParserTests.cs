using ShipLean.Application.Features.DesignReview.Agent;

namespace ShipLean.UnitTest.DesignReview;

public class DesignRefusalParserTests
{
    // The relay's own text: the fence, one line of JSON, the fence.
    private static string Block(string json) => $"```shiplean-design-refusal\n{json}\n```";

    [Test]
    public void TryParse_WithTheRelaysBlock_ShouldGiveTheMessage()
    {
        DesignRefusalParser.TryParse(Block("""{"reason":"notAllowed","message":"You are not allowed to use the design agent."}"""), out var message, out var failure).ShouldBeTrue();

        message.ShouldBe("You are not allowed to use the design agent.");
        failure.ShouldBeNull();
    }

    [Test]
    public void TryParse_WithAReplyBlockOnly_ShouldNotBeARefusalAndNotFail()
    {
        DesignRefusalParser.TryParse("```shiplean-design-reply\n{\"replies\":[]}\n```", out var message, out var failure).ShouldBeFalse();

        message.ShouldBeNull();
        failure.ShouldBeNull();
    }

    [Test]
    public void TryParse_WithTwoBlocks_ShouldFail()
    {
        var one = Block("""{"reason":"notAllowed","message":"No."}""");

        DesignRefusalParser.TryParse(one + "\n\n" + one, out _, out var failure).ShouldBeFalse();

        failure.ShouldNotBeNull().ShouldContain("2 shiplean-design-refusal blocks");
    }

    [TestCase("""{"reason":"notAllowed""", "not valid JSON")]
    [TestCase("""{"reason":"somethingElse","message":"No."}""", "reason notAllowed")]
    [TestCase("""{"reason":"notAllowed","message":"  "}""", "needs a message")]
    public void TryParse_WithAnUnusableBlock_ShouldFailSayingWhy(string json, string expected)
    {
        DesignRefusalParser.TryParse(Block(json), out var message, out var failure).ShouldBeFalse();

        message.ShouldBeNull();
        failure.ShouldNotBeNull().ShouldContain(expected);
    }

    [Test]
    public void TryParse_WithAnOverLongMessage_ShouldFailAndNotCut()
    {
        var tooLong = new string('x', DesignRefusalParser.MaxMessage + 1);

        DesignRefusalParser.TryParse(Block($$"""{"reason":"notAllowed","message":"{{tooLong}}"}"""), out var message, out var failure).ShouldBeFalse();

        message.ShouldBeNull();
        failure.ShouldNotBeNull().ShouldContain("past the 2000 limit");
    }
}
