using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The General tab. AgentConnections are the names that can be picked.
internal sealed record GeneralSettingsLine(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("working_days")] IReadOnlyList<int> WorkingDays,
    [property: JsonPropertyName("holiday_country")] string? HolidayCountry,
    [property: JsonPropertyName("meetings_enabled")] bool MeetingsEnabled,
    [property: JsonPropertyName("design_enabled")] bool DesignEnabled,
    [property: JsonPropertyName("design_review_enabled")] bool DesignReviewEnabled,
    [property: JsonPropertyName("rituals_enabled")] bool RitualsEnabled,
    [property: JsonPropertyName("sprints_enabled")] bool SprintsEnabled,
    [property: JsonPropertyName("findings_enabled")] bool FindingsEnabled,
    [property: JsonPropertyName("findings_app_name")] string? FindingsAppName,
    [property: JsonPropertyName("bug_severity_weights")] IReadOnlyDictionary<int, int> BugSeverityWeights,
    [property: JsonPropertyName("repo_url")] string? RepoUrl,
    [property: JsonPropertyName("repo_base_branch")] string? RepoBaseBranch,
    [property: JsonPropertyName("agent_connection")] string? AgentConnection,
    [property: JsonPropertyName("ui_source_folders")] IReadOnlyList<string> UiSourceFolders,
    [property: JsonPropertyName("agent_connections")] IReadOnlyList<string> AgentConnections);
