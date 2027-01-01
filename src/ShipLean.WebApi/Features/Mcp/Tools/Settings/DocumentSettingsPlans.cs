using System.Globalization;
using System.Text.Json;
using Agoda.IoC.Core;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Usage;
using ShipLean.WebApi.Features.Mcp.Resolve;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// General and Sprints & forecast: two sections of the document IProjectSettings saves. The rest of the document is sent as it is.
[RegisterPerRequest]
public sealed class DocumentSettingsPlans(IProjectSettings settings)
{
    private static readonly StateChanges NoStates = new([], [], [], []);

    public async Task<PlannedSettings> GeneralAsync(Guid projectId, GeneralSettingsInput input, CancellationToken cancellationToken)
    {
        var current = await settings.GetAsync(projectId, cancellationToken);
        var before = current.General;
        var after = Kept(before) with
        {
            Name = input.Name?.Trim() ?? before.Name,
            Description = input.Description ?? before.Description,
            WorkingDays = input.WorkingDays is { } days ? [.. days.Distinct().Order()] : before.WorkingDays,
            AgentConnectionId = input.AgentConnection is { } connection ? ConnectionId(before, connection) : before.AgentConnectionId,
            RepoUrl = Text(input.RepoUrl, before.RepoUrl),
            RepoBaseBranch = Text(input.RepoBaseBranch, before.RepoBaseBranch),
            HolidayCountry = Text(input.HolidayCountry, before.HolidayCountry)?.ToUpperInvariant(),
            BugSeverityWeights = Merged(before.BugSeverityWeights, input.BugSeverityWeights),
            MeetingsEnabled = input.MeetingsEnabled ?? before.MeetingsEnabled,
            DesignEnabled = input.DesignEnabled ?? before.DesignEnabled,
            DesignReviewEnabled = input.DesignReviewEnabled ?? before.DesignReviewEnabled,
            RitualsEnabled = input.RitualsEnabled ?? before.RitualsEnabled,
            SprintsEnabled = input.SprintsEnabled ?? before.SprintsEnabled,
            // As the save writes them, so the preview shows the folders that will be saved and a restated list is no change.
            UiSourceFolders = input.UiSourceFolders is { } folders ? settings.AsSavedFolders(folders) : before.UiSourceFolders,
        };
        after = after with
        {
            FindingsEnabled = input.FindingsEnabled ?? before.FindingsEnabled,
            // As the save writes it, so the preview shows the name that turning Findings on will take.
            // A blank project name gives none to take: the save's own check then answers, on the project's name.
            FindingsAppName = string.IsNullOrWhiteSpace(after.Name)
                ? before.FindingsAppName
                : settings.AsSavedFindingsName(input.FindingsAppName, before.FindingsAppName, input.FindingsEnabled ?? before.FindingsEnabled, after.Name),
        };
        var changes = new SettingChanges();
        changes.Add("name", before.Name, after.Name);
        changes.Add("description", before.Description, after.Description);
        changes.Add("working_days", Days(before.WorkingDays), Days(after.WorkingDays));
        changes.Add("holiday_country", before.HolidayCountry, after.HolidayCountry);
        changes.Add("meetings_enabled", before.MeetingsEnabled, after.MeetingsEnabled == true);
        changes.Add("design_enabled", before.DesignEnabled, after.DesignEnabled == true);
        changes.Add("design_review_enabled", before.DesignReviewEnabled, after.DesignReviewEnabled == true);
        changes.Add("rituals_enabled", before.RitualsEnabled, after.RitualsEnabled == true);
        changes.Add("sprints_enabled", before.SprintsEnabled, after.SprintsEnabled == true);
        changes.Add("findings_enabled", before.FindingsEnabled, after.FindingsEnabled == true);
        changes.Add("findings_app_name", before.FindingsAppName, after.FindingsAppName);
        changes.Add("bug_severity_weights", Weights(before.BugSeverityWeights), Weights(after.BugSeverityWeights));
        changes.Add("repo_url", before.RepoUrl, after.RepoUrl);
        changes.Add("ui_source_folders", Folders(before.UiSourceFolders), Folders(after.UiSourceFolders));
        changes.Add("repo_base_branch", before.RepoBaseBranch ?? "main", after.RepoBaseBranch ?? "main");
        changes.Add("agent_connection", ConnectionName(before, before.AgentConnectionId), ConnectionName(before, after.AgentConnectionId));
        var capacity = changes.Lines.Any(line => line.Field is "working_days" or "holiday_country");
        return Planned(projectId, "general", "general", changes, capacity ? ["Sprint capacity is recalculated for the new working days and holidays."] : [],
            new ProjectSettingsChange(after, KeptUnit(current.Sprints), NoStates));
    }

    public async Task<PlannedSettings> SprintsAsync(Guid projectId, SprintSettingsInput input, CancellationToken cancellationToken)
    {
        var current = await settings.GetAsync(projectId, cancellationToken);
        var before = current.Sprints;
        var after = new ProjectForecastSettings(
            input.VelocityWindow ?? before.VelocityWindow,
            input.VelocityOverride is { } points ? Override(points) : before.VelocityOverride,
            input.SprintNaming is { } naming ? SettingsWire.Parse<SprintNaming>(naming, "sprints.sprint_naming") : before.SprintNaming,
            input.EstimateUnit is { } unit ? SettingsWire.Parse<EstimateUnit>(unit, "sprints.estimate_unit") : before.EstimateUnit);
        var changes = new SettingChanges();
        changes.Add("velocity_window", Number(before.VelocityWindow), Number(after.VelocityWindow));
        changes.Add("velocity_override", Number(before.VelocityOverride), Number(after.VelocityOverride));
        changes.Add("sprint_naming", Naming(before.SprintNaming), Naming(after.SprintNaming));
        changes.Add("estimate_unit", SettingsWire.Of(before.EstimateUnit!), SettingsWire.Of(after.EstimateUnit!));
        IReadOnlyList<string> notes = before.EstimateUnit == EstimateUnit.Points && after.EstimateUnit == EstimateUnit.Tokens
            ? TagsNotes((await settings.EstimateSwitchAsync(projectId, cancellationToken)).TaggedTasks)
            : [];
        return Planned(projectId, "sprints", "sprints", changes, notes, new ProjectSettingsChange(Kept(current.General), input.EstimateUnit is null ? KeptUnit(after) : after, NoStates));
    }

    public PlannedSettings Planned(Guid projectId, string section, string tab, SettingChanges changes, IReadOnlyList<string> notes, ProjectSettingsChange change)
        => new(
            section, tab, changes, notes,
            token => settings.CheckAsync(projectId, change, token),
            token => settings.SaveAsync(projectId, change, UsageSurface.Mcp, token),
            UsageEventNames.ProjectSettingsChanged);

    // A save that leaves the unit out keeps it (C7), so a plan that was not asked for one never writes back the unit it read.
    public static ProjectForecastSettings KeptUnit(ProjectForecastSettings sprints) => sprints with { EstimateUnit = null };

    public static ProjectGeneralPut Kept(ProjectGeneralSettings general) => new(
        general.Name, general.Description, general.WorkingDays, general.AgentConnectionId, general.RepoUrl, general.RepoBaseBranch, general.HolidayCountry,
        ProvidedAgentFields.All, general.BugSeverityWeights, general.MeetingsEnabled, general.DesignEnabled, general.DesignReviewEnabled, general.RitualsEnabled, general.SprintsEnabled, general.UiSourceFolders, general.FindingsEnabled, general.FindingsAppName);

    // An item that already has an estimate keeps it and only loses the tag.
    private static string[] TagsNotes(int tagged) => tagged switch
    {
        0 => [],
        1 => ["1 item has a ctx: tag. The tag is removed, and becomes the estimate if the item has none."],
        _ => [$"{tagged} items have a ctx: tag. The tags are removed, and become the estimate of each item that has none."],
    };

    private static string? Folders(IReadOnlyList<string> folders) => folders.Count == 0 ? null : string.Join(", ", folders);

    // Left out keeps the value; empty clears it.
    private static string? Text(string? wanted, string? current)
    {
        if (wanted is null)
        {
            return current;
        }

        return string.IsNullOrWhiteSpace(wanted) ? null : wanted.Trim();
    }

    private static Guid? ConnectionId(ProjectGeneralSettings general, string wanted)
        => string.IsNullOrWhiteSpace(wanted)
            ? null
            : NameMatcher.Pick(
                [.. general.AgentConnections.Where(c => !c.Archived)], [.. general.AgentConnections.Where(c => c.Archived)], wanted, "general.agent_connection", "agent connection",
                c => [c.Name], c => [c.Name], c => c.Name).Match.Id;

    private static string? ConnectionName(ProjectGeneralSettings general, Guid? id) => general.AgentConnections.FirstOrDefault(c => c.Id == id)?.Name;

    private static Dictionary<int, int> Merged(IReadOnlyDictionary<int, int> current, IReadOnlyDictionary<int, int>? wanted)
    {
        var merged = current.ToDictionary();
        foreach (var (severity, weight) in wanted ?? new Dictionary<int, int>())
        {
            merged[severity] = weight;
        }

        return merged;
    }

    private static decimal? Override(JsonElement value) => value switch
    {
        { ValueKind: JsonValueKind.Number } when value.TryGetDecimal(out var points) => points,
        { ValueKind: JsonValueKind.String } when NameMatcher.Same(value.GetString()!, "none") => null,
        { ValueKind: JsonValueKind.String } when decimal.TryParse(value.GetString(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var points) => points,
        _ => throw ApiException.Validation("velocity_override is a number of points, or none.", "sprints.velocity_override"),
    };

    private static string? Naming(SprintNaming? naming) => naming is { } value ? SettingsWire.Of(value) : null;

    private static string Days(IReadOnlyList<int> days)
        => string.Join(", ", days.Select(day => day is >= 1 and <= 7 ? CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedDayName((DayOfWeek)(day % 7)) : Number(day)));

    private static string Weights(IReadOnlyDictionary<int, int> weights) => string.Join(", ", weights.OrderBy(w => w.Key).Select(w => $"{w.Key}: {w.Value}"));

    private static string Number(decimal? value) => value?.ToString("0.##", CultureInfo.InvariantCulture) ?? "none";
}
