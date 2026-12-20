namespace ShipLean.Application.Features.Mcp.Agents;

// The ritual a session belongs to and the run it is the session of, for get_agent_session.
public sealed record RitualSessionRef(Guid ProjectId, string ProjectKey, Guid RitualId, string Ritual, Guid RunId);
