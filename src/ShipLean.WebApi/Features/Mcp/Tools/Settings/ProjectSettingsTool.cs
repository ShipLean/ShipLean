using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Inspection;
using ShipLean.Contracts.IssueIntake;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Projects;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// Reads Project settings, section by section, from the services its tabs use. Member. A secret is only ever said to be set or not.
[McpServerToolType]
internal sealed class ProjectSettingsTool(
    ProjectResolver projects, IProjectAccess access, CaptureSupport support, IProjectSettings settings, IProjectIssueIntake intake, IDemoSettings demos, IInspectionProjectSettings inspection)
{
    private static readonly string[] Document = ["general", "sprints", "states", "members"];
    private static readonly string[] Sections = [.. Document, "issue_intake", "demos", "youtube", "inspection"];

    [McpServerTool(Name = "project_settings"), McpScope(McpScopes.Read)]
    [Description("Read a project's settings: general (name, working days, holidays, meetings, bug weights, repository, agent connection), sprints (velocity, naming and estimate unit), states, members, issue_intake (GitHub), demos, youtube (whether a channel is connected, its visibility and why the last check failed) and inspection. Pass `section` for one of them. Tokens and secrets are never returned, only whether one is set. To change a setting use update_project_settings; for a YouTube channel use check_youtube_channel; prompts are read with prompts.")]
    public async Task<CallToolResult> ProjectSettings(
        [Description("The project key, such as SHIP. Needed when the user is in more than one project.")] string? project = null,
        [Description("general, sprints, states, members, issue_intake, demos, youtube or inspection. Leave it out for all of them.")] string? section = null,
        CancellationToken cancellationToken = default)
    {
        var resolved = await projects.ResolveAsync(project, forWrite: false, cancellationToken);
        var role = await access.RequireAsync(resolved.Id, ProjectRole.Member, cancellationToken);
        var only = string.IsNullOrWhiteSpace(section) ? null : section.Trim().ToLowerInvariant();
        if (only is not null && !Sections.Contains(only))
        {
            throw ApiException.Validation($"There is no section \"{section}\". Use one of: {string.Join(", ", Sections)}.", "section");
        }

        bool Wants(string name) => only is null || only == name;
        var document = Document.Any(Wants) ? await settings.GetAsync(resolved.Id, cancellationToken) : null;
        var demo = Wants("demos") || Wants("youtube") ? await demos.GetAsync(resolved.Id, cancellationToken) : null;
        var result = new ProjectSettingsResult(
            resolved.Key,
            McpOpenUrls.ProjectSettings(await support.BaseUrlAsync(cancellationToken), resolved.Key, Tab(only)),
            role >= ProjectRole.Admin,
            Wants("general") ? General(document!.General) : null,
            Wants("sprints") ? new SprintSettingsLine(document!.Sprints.VelocityWindow, document.Sprints.VelocityOverride, SettingsWire.Of(document.Sprints.SprintNaming!), SettingsWire.Of(document.Sprints.EstimateUnit!)) : null,
            Wants("states") ? [.. StateSettingsPlans.Shown(document!.States).Select(s => new StateSettingsLine(CaptureSupport.TypeName(s.Type), s.Name, SettingsWire.Of(s.Category), s.ItemCount))] : null,
            Wants("members") ? [.. document!.Members.Select(m => new MemberSettingsLine(m.User.Name, m.Email, SettingsWire.Of(m.Role), SettingsWire.Of(m.Status)))] : null,
            Wants("issue_intake") ? Intake(await intake.GetAsync(resolved.Id, cancellationToken)) : null,
            Wants("demos") ? new DemoSettingsLine(demo!.Automatic, demo.Environment, demo.AgentCheck.Ready, demo.AgentCheck.Message, demo.Brand.LogoUrl is not null, demo.Brand.Tokens) : null,
            Wants("youtube") ? YouTube(demo!.YouTube) : null,
            Wants("inspection") ? Inspection(await inspection.FindAsync(resolved.Key, cancellationToken)) : null);
        return PlanningReply.Of(result, only is null ? $"Settings of {resolved.Key}." : Summary(resolved.Key, only, result));
    }

    private static YouTubeSettingsLine YouTube(YouTubeProjectDto dto)
        => new(SettingsWire.Of(dto.Status), dto.ChannelTitle, dto.Visibility is { } visibility ? SettingsWire.Of(visibility) : null, dto.CheckedLabel, dto.Refusal);

    private static string Summary(string key, string section, ProjectSettingsResult result) => section switch
    {
        "youtube" => $"YouTube on {key} is {result.YouTube!.Status}{(result.YouTube.Channel is { } channel ? $": {channel}" : "")}.",
        "inspection" when result.Inspection is null => "Inspection is off on this instance.",
        _ => $"Settings of {key}: {section}.",
    };

    private static string Tab(string? section) => section switch
    {
        null => "general",
        "issue_intake" => "integrations",
        "youtube" => "demos",
        _ => section,
    };

    private static GeneralSettingsLine General(ProjectGeneralSettings g) => new(
        g.Name, g.Description, g.WorkingDays, g.HolidayCountry, g.MeetingsEnabled, g.DesignEnabled, g.DesignReviewEnabled, g.RitualsEnabled, g.SprintsEnabled, g.FindingsEnabled, g.FindingsAppName, g.BugSeverityWeights, g.RepoUrl, g.RepoBaseBranch,
        g.AgentConnections.FirstOrDefault(c => c.Id == g.AgentConnectionId)?.Name, g.UiSourceFolders, [.. g.AgentConnections.Where(c => !c.Archived).Select(c => c.Name)]);

    private static IssueIntakeSettingsLine Intake(IssueIntakeSettingsDto dto) => new(
        dto.Enabled, dto.Repository, dto.RunAs?.Name, dto.MaxRounds, dto.Readiness.HasGitHubRepository, dto.Readiness.HasAgentConnection, dto.Readiness.HasGitHubToken, dto.Readiness.HasWebhookSecret);

    private static InspectionSettingsLine? Inspection(InspectionProjectSettingsDto? dto)
        => dto is null ? null : new InspectionSettingsLine(dto.Enabled, dto.ShowContent, dto.TenantOverride, dto.SelectorOverride, dto.StoreMode);
}
