namespace ShipLean.Contracts.DesignReview;

// A batch's state: Sending (being handed to the session), Working (with the agent), Returned (the agent uploaded a version), Refused (the relay said no), Failed.
public enum DesignBatchState
{
    Sending,
    Working,
    Returned,
    Refused,
    Failed,
}
