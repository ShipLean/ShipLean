namespace ShipLean.Contracts.Agents.Cursor;

// POST /v1/agents. AgentId is bc-<session uuid>, so a second create of the same session answers 409 (counted as sent).
public sealed record CursorAgentCreate(
    string AgentId,
    string PromptText,
    string? Model,
    CursorEnv? Env,
    IReadOnlyList<CursorRepo> Repos,
    IReadOnlyList<CursorMcpServer> McpServers,
    bool AutoCreatePr);
