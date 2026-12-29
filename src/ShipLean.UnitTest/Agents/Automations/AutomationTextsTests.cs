using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;

namespace ShipLean.UnitTest.Agents.Automations;

public class AutomationTextsTests
{
    [TestCase("refused", "SHIP-1 stays in Active: AI has been working on it since 14:02. Stop the agent on the item's page to move it yourself.")]
    [TestCase("notStarted", "The move to Review started no agent. An agent session is already running on this item.")]
    [TestCase("notStartedNoReason", "The move to Review started no agent.")]
    [TestCase("stopping", "AI has not confirmed the stop yet. Until it does, a move starts no automation.")]
    public void AutomationTexts_WhenEachSentence_ShouldReadAsAgreed(string row, string expected)
    {
        var text = row switch
        {
            "refused" => AutomationTexts.RefusedMove("SHIP-1", "Active", "AI", "14:02"),
            "notStarted" => AutomationTexts.NotStarted("Review", AgentStartBlock.LiveSession),
            "notStartedNoReason" => AutomationTexts.NotStarted("Review", null),
            "stopping" => AutomationTexts.Stopping("AI"),
            _ => throw new ArgumentOutOfRangeException(nameof(row)),
        };

        text.ShouldBe(expected);
    }

    [TestCase("limit", false, "Next state: Review. Moved from Active to Review. No automation started: 3 had run in a row without a person.")]
    [TestCase("repeat", false, "Next state: Review. Moved from Active to Review. No automation started: the same one had just run.")]
    [TestCase("moved", true, "Next state: Review. Moved from Active to Review.")]
    [TestCase("none", true, "The agent named no next state. The item stayed in Active.")]
    [TestCase("unreadable", false, "The agent's next state could not be read. The item stayed in Active.")]
    [TestCase("unknown", false, "The agent asked for “Reviewed”, which is not a state of this Bug. The item stayed in Active.")]
    [TestCase("same", true, "The agent asked for Active, where the item already was.")]
    [TestCase("moveRefused", false, "The agent asked for Review, but the item could not be moved there. It stayed in Active.")]
    [TestCase("closed", true, "Moved to Closed, because pull request #7 was merged.")]
    [TestCase("tooLate", false, "The agent asked for “Review” after the lock had ended. The item was not moved.")]
    public void AutomationTexts_WhenEachOutcome_ShouldReadAsAgreed(string row, bool ok, string expected)
    {
        var result = row switch
        {
            "limit" => AutomationTexts.WithChain(AutomationTexts.Moved("Active", "Review"), "limit"),
            "repeat" => AutomationTexts.WithChain(AutomationTexts.Moved("Active", "Review"), "repeat"),
            "moved" => AutomationTexts.Moved("Active", "Review"),
            "none" => AutomationTexts.NoneNamed("Active"),
            "unreadable" => AutomationTexts.Unreadable("Active"),
            "unknown" => AutomationTexts.UnknownState("Reviewed", "Bug", "Active"),
            "same" => AutomationTexts.SameState("Active"),
            "moveRefused" => AutomationTexts.MoveRefused("Review", "Active"),
            "closed" => AutomationTexts.Closed("Closed", "pull request #7"),
            "tooLate" => AutomationTexts.TooLate("Review"),
            _ => throw new ArgumentOutOfRangeException(nameof(row)),
        };

        result.ShouldBe(new AutomationResultDto(ok, expected));
    }
}
