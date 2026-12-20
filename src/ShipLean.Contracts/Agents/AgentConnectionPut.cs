using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Contracts.Agents;

// The body of creating or editing a connection. The receiver URL is https, or http on localhost. A cursor-cloud connection sends
// Cursor settings and ApiKey instead (the receiver URL is its API origin); ApiKey is write-only, and null on an edit keeps the saved key.
public sealed record AgentConnectionPut(
    string Name,
    string ReceiverUrl,
    string Type = AgentConnectionTypes.LinearCompatible,
    CursorConnectionSettings? Cursor = null,
    string? ApiKey = null)
{
    public override string ToString() => $"AgentConnectionPut {{ Name = {Name}, Type = {Type} }}";
}
