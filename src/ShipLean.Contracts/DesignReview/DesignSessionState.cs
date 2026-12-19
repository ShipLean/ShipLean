namespace ShipLean.Contracts.DesignReview;

// The design's agent session as the Agent tab shows it. None: no session yet, or it was ended. Working: a batch is with the agent.
// Waiting: the agent finished its turn and waits for the next batch. Refused: the relay refused the last batch (Detail says why). Failed: the session failed (Detail).
public enum DesignSessionState
{
    None,
    Working,
    Waiting,
    Refused,
    Failed,
}
