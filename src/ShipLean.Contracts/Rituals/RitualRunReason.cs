namespace ShipLean.Contracts.Rituals;

// Why a run was skipped or blocked, on the wire and in the run starter.
public enum RitualRunReason
{
    StillRunning,
    WaitingForAnswer,
    Missed,
    NoConnection,
    NoRepository,
    RitualsOff,
    ActorLeft,
}
