namespace ShipLean.Contracts.Agents.Cursor;

// The bearer a Cursor call goes out with. Shared-key: the connection's key. Service-account: the creator's sub-token, minted with the
// connection's key and kept per person until 5 minutes before it expires.
public interface ICursorIdentity
{
    // Throws CursorIdentityException when Cursor refuses to mint for the person; other Cursor failures (capacity, transient) pass through.
    Task<string> BearerForAsync(AgentConnection connection, Guid creatorId, CancellationToken ct = default);

    // Forget the person's sub-token (Cursor answered 401), so the next call mints a new one.
    Task InvalidateAsync(Guid connectionId, Guid creatorId);
}
