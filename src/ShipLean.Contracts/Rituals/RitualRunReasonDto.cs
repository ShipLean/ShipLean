namespace ShipLean.Contracts.Rituals;

// Why a run was skipped or blocked, on the wire. The members and their camelCase names are those of the run starter's RitualRunReason.
public enum RitualRunReasonDto
{
    StillRunning,
    WaitingForAnswer,
    Missed,
    NoConnection,
    NoRepository,
    RitualsOff,
    ActorLeft,
}
