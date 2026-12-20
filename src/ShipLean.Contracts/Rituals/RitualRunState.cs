namespace ShipLean.Contracts.Rituals;

// A run's state on the wire. For a started run it comes from its session (submitted is Starting, inputRequired is NeedsInput);
// otherwise it is the run's outcome (Skipped, Blocked).
public enum RitualRunState
{
    Starting,
    Working,
    NeedsInput,
    Completed,
    Failed,
    Stale,
    Canceled,
    Skipped,
    Blocked,
}
