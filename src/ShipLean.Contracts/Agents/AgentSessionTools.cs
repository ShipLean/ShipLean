namespace ShipLean.Contracts.Agents;

// The MCP tools a session token may call. Every call is also limited to the session's item and its children.
public static class AgentSessionTools
{
    public const string TokenPrefix = "shl_as_";

    public static readonly IReadOnlySet<string> Allowed = new HashSet<string>(StringComparer.Ordinal)
    {
        "get_work_item", "comment", "update_progress", "report_task", "add_commits", "attach_markdown", "record_decisions", "ask", "attach_run_log",
    };
}
