using ShipLean.Application.Features.AgentDispatch.Automations;

namespace ShipLean.UnitTest.Agents.Automations;

[TestFixture]
public class AutomationChainTests
{
    [TestCase(1)]
    [TestCase(2)]
    public void Check_WhenFewerThanThreeRanInARow_ShouldBeAllowed(int depth)
    {
        AutomationChain.Check(depth, sameTransition: false).ShouldBe(AutomationChain.Verdict.Allowed);
    }

    [TestCase(3)]
    [TestCase(4)]
    public void Check_WhenThreeRanInARow_ShouldBeLimit(int depth)
    {
        AutomationChain.Check(depth, sameTransition: false).ShouldBe(AutomationChain.Verdict.Limit);
    }

    [Test]
    public void Check_WhenTheSameTransitionJustRan_ShouldBeRepeat()
    {
        AutomationChain.Check(1, sameTransition: true).ShouldBe(AutomationChain.Verdict.Repeat);
    }
}
