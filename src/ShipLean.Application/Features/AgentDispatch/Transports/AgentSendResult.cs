namespace ShipLean.Application.Features.AgentDispatch.Transports;

// What a transport says of one send. Sent: the agent has the delivery (Status is the receiver's HTTP status, null when there is none).
// Failed: it did not, and AgentDeliverySchedule says whether to try again. Capacity: the platform has no room; the deliverer does not
// retry, it ends the session failed with the end reason capacity and Reason as the detail.
public abstract record AgentSendResult
{
    private AgentSendResult()
    {
    }

    public sealed record Sent(int? Status) : AgentSendResult;

    public sealed record Failed(int? Status, string Error) : AgentSendResult;

    public sealed record Capacity(string Reason) : AgentSendResult;
}
