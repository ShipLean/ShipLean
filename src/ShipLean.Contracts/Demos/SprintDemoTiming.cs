namespace ShipLean.Contracts.Demos;

// How long a Feature's plan took, from its timeline in UTC (SHIP-2330): the execution and each wave in wave order, the list capped.
// TimelinePath is the Feature's timeline page in the app. A Feature cut to its header keeps Execution and TimelinePath only.
public sealed record SprintDemoTiming(
    SprintDemoExecution Execution,
    IReadOnlyList<SprintDemoWave> Waves,
    string TimelinePath);
