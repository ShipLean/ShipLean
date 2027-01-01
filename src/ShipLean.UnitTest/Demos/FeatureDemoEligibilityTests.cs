using System.Net;
using ShipLean.Application.Features.Demos.Feature;
using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;

namespace ShipLean.UnitTest.Demos;

[TestFixture]
public class FeatureDemoEligibilityTests
{
    // Sprints off, finished, nothing live, an agent that can start, a base URL and an analysis: nothing blocks.
    private static readonly FeatureDemoEligibilityFacts Allowed = new(false, true, false, null, true, true);

    private static IEnumerable<TestCaseData> ButtonBlocks()
    {
        yield return new TestCaseData(Allowed with { SprintsEnabled = true }, "This project plans in sprints. Make a demo from a closed sprint.", HttpStatusCode.Conflict, "conflict")
            .SetArgDisplayNames("sprints on");
        yield return new TestCaseData(Allowed with { Completed = false }, "Finish this Feature to make its demo.", HttpStatusCode.BadRequest, "validation")
            .SetArgDisplayNames("not finished");
        yield return new TestCaseData(Allowed with { LiveSession = true }, "An agent session is already making this demo.", HttpStatusCode.Conflict, "conflict")
            .SetArgDisplayNames("live session");
        yield return new TestCaseData(
            Allowed with { AgentBlock = AgentStartBlock.NoConnection },
            "This project has no agent connection. Choose one in the project's General settings.", HttpStatusCode.BadRequest, "validation")
            .SetArgDisplayNames("no agent");
        yield return new TestCaseData(
            Allowed with { AgentBlock = AgentStartBlock.NoRepository },
            "This project has no repository. Add its URL in the project's General settings.", HttpStatusCode.BadRequest, "validation")
            .SetArgDisplayNames("no repository");
        yield return new TestCaseData(
            Allowed with { AgentBlock = AgentStartBlock.AtCapacity },
            "This agent connection is at its limit of running sessions for the project. Try again when one has finished.", HttpStatusCode.BadRequest, "validation")
            .SetArgDisplayNames("at capacity");
        yield return new TestCaseData(Allowed with { HasBaseUrl = false }, SprintDemoAutomaticRun.BaseUrlMessage, HttpStatusCode.BadRequest, "validation")
            .SetArgDisplayNames("no base URL");
        yield return new TestCaseData(
            Allowed with { SprintsEnabled = true, Completed = false }, "This project plans in sprints. Make a demo from a closed sprint.", HttpStatusCode.Conflict, "conflict")
            .SetArgDisplayNames("sprints on and not finished");
        yield return new TestCaseData(Allowed with { Completed = false, LiveSession = true }, "Finish this Feature to make its demo.", HttpStatusCode.BadRequest, "validation")
            .SetArgDisplayNames("not finished and live session");
        yield return new TestCaseData(
            Allowed with { LiveSession = true, AgentBlock = AgentStartBlock.NoConnection }, "An agent session is already making this demo.", HttpStatusCode.Conflict, "conflict")
            .SetArgDisplayNames("live session and no agent");
        yield return new TestCaseData(
            Allowed with { AgentBlock = AgentStartBlock.NoConnection, HasBaseUrl = false },
            "This project has no agent connection. Choose one in the project's General settings.", HttpStatusCode.BadRequest, "validation")
            .SetArgDisplayNames("no agent and no base URL");
    }

    [TestCaseSource(nameof(ButtonBlocks))]
    public void Eligibility_WhenEachBlockApplies_ShouldGiveItsMessage(FeatureDemoEligibilityFacts facts, string message, HttpStatusCode status, string code)
    {
        var block = FeatureDemoEligibility.ForButton(facts);

        block.ShouldNotBeNull();
        (block.Message, (HttpStatusCode)block.Status, block.Code).ShouldBe((message, status, code));
    }

    [Test]
    public void Eligibility_WhenNothingBlocks_ShouldBeNull()
    {
        FeatureDemoEligibility.ForButton(Allowed).ShouldBeNull();
        FeatureDemoEligibility.ForAgent(Allowed).ShouldBeNull();
    }

    [Test]
    public void Eligibility_WhenNoAnalysis_ShouldNotBlockTheButton()
    {
        FeatureDemoEligibility.ForButton(Allowed with { HasAnalysis = false }).ShouldBeNull();
    }

    [Test]
    public void Eligibility_WhenHandedToAnAgent_ShouldSkipTheAgentStartAndNeedTheAnalysis()
    {
        var blocked = Enum.GetValues<AgentStartBlock>().Select(kind => Allowed with { AgentBlock = kind }).ToList();

        var block = FeatureDemoEligibility.ForAgent(blocked[0] with { HasAnalysis = false });

        blocked.Select(FeatureDemoEligibility.ForAgent).ShouldAllBe(refusal => refusal == null);
        block.ShouldNotBeNull();
        (block.Message, block.Code).ShouldBe((FeatureDemoEligibility.NoAnalysisMessage, ApiErrorCodes.Conflict));
    }

    [Test]
    public void Eligibility_WhenHandedToAnAgent_ShouldKeepTheOtherBlocksAheadOfTheAnalysis()
    {
        var unanalysed = Allowed with { HasAnalysis = false };

        var messages = new[]
        {
            unanalysed with { SprintsEnabled = true }, unanalysed with { Completed = false }, unanalysed with { LiveSession = true }, unanalysed with { HasBaseUrl = false },
        }.Select(facts => FeatureDemoEligibility.ForAgent(facts)?.Message);

        messages.ShouldBe(
        [
            FeatureDemoEligibility.SprintsOnMessage, FeatureDemoEligibility.NotFinishedMessage, FeatureDemoEligibility.LiveSessionMessage, SprintDemoAutomaticRun.BaseUrlMessage,
        ]);
    }
}
