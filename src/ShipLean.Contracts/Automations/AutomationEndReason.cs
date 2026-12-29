namespace ShipLean.Contracts.Automations;

// Why a run ended (camelCase in automation_run.end_reason).
public enum AutomationEndReason
{
    NotStarted,
    Moved,
    Stayed,
    BadBlock,
    UnknownState,
    SameState,
    MoveRefused,
    Closed,
    Failed,
    Stopped,
    Stale,
    Expired,
    Overtaken,
}
