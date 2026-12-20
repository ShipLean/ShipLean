namespace ShipLean.Contracts.Agents.Cursor;

// How a cursor-cloud connection authenticates as the person who started a session: the connection's key mints a sub-token per
// person (ServiceAccount), or the key itself is used for everyone (SharedKey).
public static class CursorAuthModes
{
    public const string ServiceAccount = "serviceAccount";
    public const string SharedKey = "sharedKey";
}
