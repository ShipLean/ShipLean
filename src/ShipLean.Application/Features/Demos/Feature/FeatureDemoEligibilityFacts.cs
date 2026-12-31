using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.Demos.Feature;

// What may-a-demo-be-asked-for depends on. LiveSession is one on the demo's hidden item. HasAnalysis matters only to a hand-over to an agent:
// the button waits for the analysis instead of being refused.
// AgentBlock is why the project's agent can't start (IAgentSessionStarter.PlanProjectAsync), null when it can.
public sealed record FeatureDemoEligibilityFacts(
    bool SprintsEnabled, bool Completed, bool LiveSession, AgentStartBlock? AgentBlock, bool HasBaseUrl, bool HasAnalysis);
