using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// The body of POST /v1/agents for one session: the agent id is derived from the session, so a second create of it answers 409.
internal static class CursorCreateBody
{
    public const string AgentIdPrefix = "bc-";

    public static string AgentIdFor(Guid sessionId) => AgentIdPrefix + sessionId;

    // The prompt is the delivery's rendered context. A pool name runs the agent on that self-hosted pool; no pool runs it on Cursor's cloud.
    public static CursorAgentCreate Build(Guid sessionId, string promptText, CursorConnectionSettings settings, string repoUrl, string? baseBranch, CursorMcpServer mcp)
        => new(
            AgentIdFor(sessionId),
            promptText,
            string.IsNullOrWhiteSpace(settings.DefaultModel) ? null : settings.DefaultModel,
            string.IsNullOrWhiteSpace(settings.Pool) ? null : new CursorEnv("pool", settings.Pool),
            [new CursorRepo(repoUrl, baseBranch)],
            [mcp],
            settings.AutoCreatePr);
}
