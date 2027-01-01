using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The General fields an agent wants changed. A field left out keeps its value; an empty text clears one that can be cleared.
public sealed record GeneralSettingsInput
{
    [JsonPropertyName("name"), Description("The project's name.")]
    public string? Name { get; init; }

    [JsonPropertyName("description"), Description("What the project is for.")]
    public string? Description { get; init; }

    [JsonPropertyName("working_days"), Description("Every working day, 1 (Monday) to 7 (Sunday); replaces the old list.")]
    public IReadOnlyList<int>? WorkingDays { get; init; }

    [JsonPropertyName("holiday_country"), Description("The two-letter code of the country whose public holidays the project skips. Empty for none.")]
    public string? HolidayCountry { get; init; }

    [JsonPropertyName("meetings_enabled"), Description("Whether the project keeps meetings.")]
    public bool? MeetingsEnabled { get; init; }

    [JsonPropertyName("design_enabled"), Description("Whether the project turns the Design section on (Design › Mock-ups).")]
    public bool? DesignEnabled { get; init; }

    [JsonPropertyName("design_review_enabled"), Description("Whether the project reviews designs: HTML pages on a Feature marked as designs get a review page with comments and answers. Needs design_enabled on; refused while Design is off.")]
    public bool? DesignReviewEnabled { get; init; }

    [JsonPropertyName("rituals_enabled"), Description("Whether the project runs rituals: saved prompts an agent runs on a schedule. Needs an agent connection; refused without one.")]
    public bool? RitualsEnabled { get; init; }

    [JsonPropertyName("sprints_enabled"), Description("Whether the project plans in sprints.")]
    public bool? SprintsEnabled { get; init; }

    [JsonPropertyName("findings_enabled"), Description("Whether the project collects findings: what people and agents use in its app.")]
    public bool? FindingsEnabled { get; init; }

    [JsonPropertyName("findings_app_name"), Description("The name the app sends with its findings, 1 to 60 characters; one project per name has Findings on. Empty keeps the saved name, and with none saved the project's own name is used.")]
    public string? FindingsAppName { get; init; }

    [JsonPropertyName("bug_severity_weights"), Description("The weight of each bug severity, 1 (critical) to 4 (low), such as {\"1\": 8}. A severity left out keeps its weight.")]
    public IReadOnlyDictionary<int, int>? BugSeverityWeights { get; init; }

    [JsonPropertyName("repo_url"), Description("The project's git repository. Empty for none.")]
    public string? RepoUrl { get; init; }

    [JsonPropertyName("repo_base_branch"), Description("The branch agents start from. Empty for main.")]
    public string? RepoBaseBranch { get; init; }

    [JsonPropertyName("ui_source_folders"), Description("The folders of user interface code, each a path from the repository root, such as web/src; replaces the old list. Empty for none. A planned task whose brief names a path under one of them needs a mock-up.")]
    public IReadOnlyList<string>? UiSourceFolders { get; init; }

    [JsonPropertyName("agent_connection"), Description("The name of the agent connection the project uses. Empty for none.")]
    public string? AgentConnection { get; init; }
}
