namespace ShipLean.Application.Features.Demos.Feature;

// What may-a-demo-be-asked-for depends on. LiveSession is one on the demo's hidden item. HasAnalysis matters only to a hand-over to an agent:
// the button waits for the analysis instead of being refused.
public sealed record FeatureDemoEligibilityFacts(
    bool SprintsEnabled, bool Completed, bool LiveSession, bool HasAgentConnection, bool HasBaseUrl, bool HasAnalysis);
