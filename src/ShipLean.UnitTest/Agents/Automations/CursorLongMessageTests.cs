using NUnit.Framework;
using Shouldly;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Application.Features.AgentDispatch.Cursor;

namespace ShipLean.UnitTest.Agents.Automations;

[TestFixture]
public sealed class CursorLongMessageTests
{
    private const string Block = "```shiplean-state\nResolved\n```";

    [TestCase("", TestName = "Limit_WhenALongMessageEndsWithAClosingBlock_ShouldKeepTheBlock")]
    [TestCase("```text\n", TestName = "Limit_WhenTheCutFallsInsideABacktickFence_ShouldKeepTheBlock")]
    [TestCase("~~~\n", TestName = "Limit_WhenTheCutFallsInsideATildeFence_ShouldKeepTheBlock")]
    public void Limit_WhenTheMessageIsTooLong_ShouldKeepTheClosingBlock(string opening)
    {
        var closing = opening.Length == 0 ? "" : $"\n{opening[..3]}";
        var message = $"Start\n\n{opening}{new string('x', AgentReports.MaxActivityText)}{closing}\n\n{Block}";

        var cut = CursorRunMap.Limit(message);

        cut.ShouldNotBeNull();
        cut.Length.ShouldBeLessThanOrEqualTo(AgentReports.MaxActivityText);
        cut.ShouldStartWith("Start");
        var parsed = ClosingState.Parse(cut);
        parsed.Kind.ShouldBe(ClosingStateKind.Named);
        parsed.Name.ShouldBe("Resolved");
        CursorRunMap.Limit(cut).ShouldBe(cut);
    }

    [Test]
    public void Limit_WhenALongMessageHasNoClosingBlock_ShouldKeepItsStart()
    {
        var message = new string('x', AgentReports.MaxActivityText) + "the end";

        CursorRunMap.Limit(message).ShouldBe(message[..AgentReports.MaxActivityText]);
    }
}
