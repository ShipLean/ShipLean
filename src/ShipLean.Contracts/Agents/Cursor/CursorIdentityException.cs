namespace ShipLean.Contracts.Agents.Cursor;

// Cursor would not mint a sub-token for the session's creator. The message is the plain reason the session ends with.
public sealed class CursorIdentityException(string message, Exception inner) : Exception(message, inner)
{
}
