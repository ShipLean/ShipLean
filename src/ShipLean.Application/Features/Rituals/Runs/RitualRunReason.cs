namespace ShipLean.Application.Features.Rituals.Runs;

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
