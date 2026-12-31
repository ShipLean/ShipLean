using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Demos.Feature;

// May a demo of a Feature be asked for? The GET and both ways of asking use this one rule, so they can't disagree. Pure; the first block wins.
public static class FeatureDemoEligibility
{
    public const string SprintsOnMessage = "This project plans in sprints. Make a demo from a closed sprint.";

    public const string NotFinishedMessage = "Finish this Feature to make its demo.";

    public const string LiveSessionMessage = "An agent session is already making this demo.";

    public const string NoAnalysisMessage =
        "This Feature has no retro analysis saved since it was finished, so its demo cannot be made yet. Run the analysis first: call planning_guide with part retro_analysis, "
        + "with this Feature as the scope, and save it. Then call create_feature_demo again.";

    // The Create demo button, and what the Demo page says beside it. Null when nothing blocks.
    public static ApiException? ForButton(FeatureDemoEligibilityFacts facts)
        => ForAsking(facts) ?? ForWork(facts) ?? ForAgentStart(facts) ?? ForBaseUrl(facts);

    // A hand-over to an agent that films the video itself: it starts no agent, and it needs the analysis now.
    public static ApiException? ForAgent(FeatureDemoEligibilityFacts facts)
        => ForAsking(facts) ?? ForWork(facts) ?? ForBaseUrl(facts) ?? (facts.HasAnalysis ? null : ApiException.Conflict(NoAnalysisMessage));

    private static ApiException? ForAsking(FeatureDemoEligibilityFacts facts)
    {
        if (facts.SprintsEnabled)
        {
            return ApiException.Conflict(SprintsOnMessage);
        }

        return facts.Completed ? null : ApiException.Validation(NotFinishedMessage);
    }

    private static ApiException? ForWork(FeatureDemoEligibilityFacts facts)
        => facts.LiveSession ? ApiException.Conflict(LiveSessionMessage) : null;

    private static ApiException? ForAgentStart(FeatureDemoEligibilityFacts facts)
        => facts.AgentBlock is { } block ? ApiException.Validation(AgentStartMessages.For(block)) : null;

    private static ApiException? ForBaseUrl(FeatureDemoEligibilityFacts facts)
        => facts.HasBaseUrl ? null : ApiException.Validation(SprintDemoAutomaticRun.BaseUrlMessage);
}
