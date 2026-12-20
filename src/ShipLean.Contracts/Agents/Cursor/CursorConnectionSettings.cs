namespace ShipLean.Contracts.Agents.Cursor;

// The settings of a cursor-cloud connection (stored in agent_connection.cursor). Auth is one of CursorAuthModes; Pool empty means
// Cursor's own cloud; AgentOrigin empty means the instance base url, which is where the agent reaches ShipLean.
public sealed record CursorConnectionSettings(
    string ApiOrigin = CursorConnectionSettings.DefaultApiOrigin,
    string Auth = CursorAuthModes.ServiceAccount,
    string? Pool = null,
    string? DefaultModel = null,
    string? AgentOrigin = null,
    bool AutoCreatePr = true,
    bool DemoCapable = false,
    int MaxLiveSessionsPerProject = CursorConnectionSettings.DefaultMaxLiveSessionsPerProject)
{
    public const string DefaultApiOrigin = "https://api.cursor.com";
    public const int DefaultMaxLiveSessionsPerProject = 5;
    public const int MinLiveSessionsPerProject = 1;
    public const int MaxLiveSessionsPerProjectLimit = 50;
}
