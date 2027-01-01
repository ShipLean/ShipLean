using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Usage;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Plan;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// Changes one section of Project settings through the service its tab uses. Without `plan` it previews; with the plan and the same arguments it saves.
// Admin. After a save it also emits the event the settings page counts, on the mcp surface.
[McpServerToolType]
internal sealed class UpdateProjectSettingsTool(
    ProjectResolver projects,
    IProjectAccess access,
    CaptureSupport support,
    PlanEnvelope envelope,
    DocumentSettingsPlans documents,
    StateSettingsPlans workflow,
    FeatureSettingsPlans features,
    ICurrentUser currentUser,
    IUsageEvents events,
    IUsageScope scope,
    TimeProvider time)
{
    private const string PlanKind = "update_project_settings";
    private const int MaxShown = 200;

    [McpServerTool(Name = "update_project_settings"), McpScope(McpScopes.Plan, PreviewScope = McpScopes.Read)]
    [Description("Change one section of a project's settings: pass exactly one of general, sprints, states, issue_intake, demos, brand or inspection, holding only the fields to change. Without `plan` it only previews: each field with its value now and after, and what else the change does. Call again with the same arguments and the `plan` it returned to save. If a setting changed in between, the save is refused: preview again. Members, roles, the demo logo and connecting or disconnecting YouTube are changed on the settings page only; for YouTube's visibility use check_youtube_channel, and for prompts save_prompt. Only a project admin can change settings, and only when the person you work for asks.")]
    public async Task<CallToolResult> UpdateProjectSettings(
        [Description("Name, description, working days, holidays, meetings, Design, Findings (findings_enabled, findings_app_name), bug weights, repository and agent connection.")] GeneralSettingsInput? general = null,
        [Description("Velocity and sprint naming.")] SprintSettingsInput? sprints = null,
        [Description("The workflow states of each work item type.")] StateSettingsInput? states = null,
        [Description("GitHub issue intake.")] IssueIntakeSettingsInput? issue_intake = null,
        [Description("Sprint demos.")] DemoSettingsInput? demos = null,
        [Description("The look of sprint demos.")] DemoBrandSettingsInput? brand = null,
        [Description("Agent runs on the project.")] InspectionSettingsInput? inspection = null,
        [Description("The project key, such as SHIP. Needed when the user is in more than one project.")] string? project = null,
        [Description("The plan a preview returned. Pass it with the same arguments to save.")] string? plan = null,
        CancellationToken cancellationToken = default)
    {
        var started = time.GetTimestamp();
        var resolved = await projects.ResolveAsync(project, forWrite: true, cancellationToken);
        await access.RequireAsync(resolved.Id, ProjectRole.Admin, cancellationToken);
        object?[] given = [general, sprints, states, issue_intake, demos, brand, inspection];
        var sections = given.OfType<object>().ToList();
        if (sections.Count != 1)
        {
            throw ApiException.Validation("Change one section per call: general, sprints, states, issue_intake, demos, brand or inspection.");
        }

        var arguments = Digest(new { Section = sections[0].GetType().Name, Fields = sections[0] });
        var expected = plan is null ? null : envelope.Open<UpdateSettingsPlan>(PlanKind, plan, resolved.Id);
        if (expected is not null && expected.Arguments != arguments)
        {
            throw ApiException.Validation("The arguments changed since the preview. Preview again.", "plan");
        }

        var planned = await PlanAsync(resolved, sections[0], cancellationToken);
        var lines = planned.Changes.Lines;
        var sealedPlan = new UpdateSettingsPlan(arguments, Digest(new { lines, planned.Notes }));
        if (expected is not null && expected != sealedPlan)
        {
            throw ApiException.Conflict("The settings changed since the preview. Nothing was saved. Preview again.");
        }

        if (lines.Count == 0)
        {
            throw ApiException.Validation($"Nothing would change in {planned.Section}: every field you gave already has that value.", planned.Section);
        }

        var openUrl = McpOpenUrls.ProjectSettings(await support.BaseUrlAsync(cancellationToken), resolved.Key, planned.Tab);
        if (expected is not null)
        {
            await planned.Save(cancellationToken);
            if (planned.UsageEvent is { } usageEvent)
            {
                SelfEmittedUsage.TrackOk(events, scope, time, started, usageEvent, currentUser.Id, "tool:update_project_settings", resolved.Id, surface: UsageSurface.Mcp);
            }

            return PlanningReply.Of(
                new UpdateProjectSettingsResult(resolved.Key, openUrl, true, planned.Section, lines, planned.Notes, null, null),
                $"Saved {planned.Section} in {resolved.Key}: {string.Join(", ", lines.Select(line => line.Field))}.", Table(lines, planned.Notes));
        }

        await planned.Check(cancellationToken);
        return PlanningReply.Of(
            new UpdateProjectSettingsResult(
                resolved.Key, openUrl, false, planned.Section, lines, planned.Notes, envelope.Seal(PlanKind, resolved.Id, sealedPlan), (int)PlanEnvelope.Lifetime.TotalMinutes),
            $"Preview: would change {lines.Count} setting{(lines.Count == 1 ? "" : "s")} in {planned.Section} of {resolved.Key}. Nothing was written; call update_project_settings again with the same arguments and the `plan` value from the JSON below to save.",
            Table(lines, planned.Notes));
    }

    private Task<PlannedSettings> PlanAsync(ResolvedProject project, object section, CancellationToken cancellationToken) => section switch
    {
        GeneralSettingsInput general => documents.GeneralAsync(project.Id, general, cancellationToken),
        SprintSettingsInput sprints => documents.SprintsAsync(project.Id, sprints, cancellationToken),
        StateSettingsInput states => workflow.PlanAsync(project.Id, states, cancellationToken),
        IssueIntakeSettingsInput intake => features.IssueIntakeAsync(project.Id, intake, cancellationToken),
        DemoSettingsInput demos => features.DemosAsync(project.Id, demos, cancellationToken),
        DemoBrandSettingsInput brand => features.DemoBrandAsync(project.Id, brand, cancellationToken),
        InspectionSettingsInput inspection => features.InspectionAsync(project.Key, inspection, cancellationToken),
        _ => throw new InvalidOperationException($"No plan for {section.GetType().Name}."),
    };

    private static string Digest(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));

    private static string Table(IReadOnlyList<SettingChangeLine> lines, IReadOnlyList<string> notes)
    {
        var text = new StringBuilder("| Setting | Now | After |\n|---|---|---|\n");
        foreach (var line in lines)
        {
            text.Append($"| {Cell(line.Field)} | {Cell(line.From)} | {Cell(line.To)} |\n");
        }

        foreach (var note in notes)
        {
            text.Append($"\n{note}");
        }

        return text.ToString();
    }

    // One table cell: one line, no column break, and not the whole of a long text (the JSON has it).
    private static string Cell(string value)
    {
        var line = value.ReplaceLineEndings(" ").Replace("|", "\\|", StringComparison.Ordinal);
        return line.Length > MaxShown ? line[..MaxShown] + "…" : line;
    }
}
