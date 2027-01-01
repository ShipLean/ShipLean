using System.Text.Json;
using ShipLean.Contracts.Projects;

namespace ShipLean.Application.Features.ProjectSettings;

// The project columns the settings page shows; Dapper maps the columns onto the constructor by name.
internal sealed record ProjectRow(
    string Key, string Name, string Description, string WorkingDays, int VelocityWindow, decimal? VelocityOverride,
    Guid? AgentConnectionId, string? RepoUrl, string? RepoBaseBranch, string Naming, string? HolidayCountry,
    string BugSeverityWeights, bool MeetingsEnabled, bool DesignEnabled, bool DesignReviewEnabled, bool RitualsEnabled, bool SprintsEnabled, string UiFolderLines, string Unit, bool FindingsEnabled, string? FindingsAppName)
{
    public const string Select =
        "SELECT key, name, description, array_to_string(working_days, ',') AS workingDays, velocity_window AS velocityWindow, velocity_override AS velocityOverride, "
        + "agent_connection_id AS agentConnectionId, repo_url AS repoUrl, repo_base_branch AS repoBaseBranch, sprint_naming AS naming, holiday_country::text AS holidayCountry, "
        + "bug_severity_weights::text AS bugSeverityWeights, meetings_enabled AS meetingsEnabled, design_enabled AS designEnabled, design_review_enabled AS designReviewEnabled, rituals_enabled AS ritualsEnabled, sprints_enabled AS sprintsEnabled, array_to_string(ui_source_folders, chr(10)) AS uiFolderLines, estimate_unit AS unit, findings_enabled AS findingsEnabled, findings_app_name AS findingsAppName FROM project WHERE id = @projectId";

    public ProjectGeneralSettings General(IReadOnlyList<AgentConnectionOption> agentConnections)
        => new(Key, Name, Description, [.. WorkingDays.Split(',').Select(int.Parse).Order()], AgentConnectionId, RepoUrl, RepoBaseBranch, HolidayCountry, agentConnections, Weights, UiSourceFolders, MeetingsEnabled, DesignEnabled, DesignReviewEnabled, RitualsEnabled, SprintsEnabled, FindingsEnabled, FindingsAppName);

    // project.bug_severity_weights: severity (1-4, text keys in the jsonb) to weight (SHIP-1398 item D16).
    public IReadOnlyDictionary<int, int> Weights => JsonSerializer.Deserialize<Dictionary<int, int>>(BugSeverityWeights)!;

    // project.ui_source_folders, which is read a line per folder: a folder holds no control character.
    public IReadOnlyList<string> UiSourceFolders => UiFolderLines.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    public EstimateUnit EstimateUnit => Enum.Parse<EstimateUnit>(Unit, ignoreCase: true);

    public ProjectForecastSettings Forecast => new(VelocityWindow, VelocityOverride, Naming == "yearQuarterNumber" ? SprintNaming.YearQuarterNumber : SprintNaming.Number, EstimateUnit);
}
