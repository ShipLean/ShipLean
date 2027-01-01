using System.Globalization;
using Agoda.IoC.Core;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Inspection;
using ShipLean.Contracts.IssueIntake;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts.Usage;
using ShipLean.WebApi.Features.Mcp.Resolve;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The sections that save on their own: GitHub issue intake, Demos, the demo brand and Inspection, each through the service its tab uses.
[RegisterPerRequest]
public sealed class FeatureSettingsPlans(IProjectIssueIntake intake, IDemoSettings demos, IDemoBrand brand, IInspectionProjectSettings inspection, ISprintsGate sprints, MemberResolver members)
{
    public async Task<PlannedSettings> IssueIntakeAsync(Guid projectId, IssueIntakeSettingsInput input, CancellationToken cancellationToken)
    {
        var before = await intake.GetAsync(projectId, cancellationToken);
        var (runAsId, runAs) = (before.RunAs?.Id, before.RunAs?.Name);
        if (input.RunAs is { } wanted)
        {
            var member = string.IsNullOrWhiteSpace(wanted) ? null : await members.ResolveAsync(projectId, wanted, "issue_intake.run_as", cancellationToken);
            (runAsId, runAs) = (member?.Id, member?.Name);
        }

        var save = new IssueIntakeSaveDto(input.Enabled ?? before.Enabled, runAsId, input.MaxRounds ?? before.MaxRounds);
        var changes = new SettingChanges();
        changes.Add("enabled", before.Enabled, save.Enabled);
        changes.Add("run_as", before.RunAs?.Name, runAs);
        changes.Add("max_rounds", before.MaxRounds.ToString(CultureInfo.InvariantCulture), save.MaxRounds.ToString(CultureInfo.InvariantCulture));
        return new PlannedSettings(
            "issue_intake", "integrations", changes,
            save.Enabled && !before.Enabled ? [$"Issues from {before.Repository} start coming in, and Story, Bug and Feature each get a Triage state if they have none."] : [],
            token => intake.CheckAsync(projectId, save, token), token => intake.SaveAsync(projectId, save, token), UsageEventNames.IssueIntakeSettingsChanged);
    }

    public async Task<PlannedSettings> DemosAsync(Guid projectId, DemoSettingsInput input, CancellationToken cancellationToken)
    {
        var before = await demos.GetAsync(projectId, cancellationToken);
        // The save keeps the stored value with sprints off, so a preview of a change would promise what isn't saved.
        if (input.Automatic is { } automatic && automatic != before.Automatic && !await sprints.IsEnabledAsync(projectId, cancellationToken))
        {
            throw ApiException.SprintsDisabled(
                "Sprints are turned off for this project, so no sprint closes and demos.automatic can't be changed. Leave it out. To make demos on a schedule, use a ritual. To make one now, call create_feature_demo with a Feature's key.");
        }

        var put = new ProjectDemoSettingsPut(input.Automatic ?? before.Automatic, input.Environment ?? before.Environment);
        var changes = new SettingChanges();
        changes.Add("automatic", before.Automatic, put.Automatic);
        changes.Add("environment", before.Environment, put.Environment);
        return new PlannedSettings(
            "demos", "demos", changes, [],
            token => demos.CheckAsync(projectId, put, token), token => demos.SaveAsync(projectId, put, token), UsageEventNames.ProjectDemoSettingsChanged);
    }

    public async Task<PlannedSettings> DemoBrandAsync(Guid projectId, DemoBrandSettingsInput input, CancellationToken cancellationToken)
    {
        var before = (await brand.ReadAsync(projectId, cancellationToken)).Tokens;
        var after = input.Tokens is null ? before : brand.CheckTokens(input.Tokens);
        var changes = new SettingChanges();
        changes.Add("tokens", before, after);
        return new PlannedSettings(
            "brand", "demos", changes, [],
            _ => Task.CompletedTask, token => brand.SaveTokensAsync(projectId, after, token), UsageEventNames.ProjectDemoBrandChanged);
    }

    public async Task<PlannedSettings> InspectionAsync(string projectKey, InspectionSettingsInput input, CancellationToken cancellationToken)
    {
        var before = await inspection.FindAsync(projectKey, cancellationToken) ?? throw ApiException.NotFound("Inspection is off on this instance.");
        var after = before with
        {
            Enabled = input.Enabled ?? before.Enabled,
            ShowContent = input.ShowContent ?? before.ShowContent,
            TenantOverride = input.TenantOverride?.Trim() ?? before.TenantOverride,
            SelectorOverride = input.SelectorOverride?.Trim() ?? before.SelectorOverride,
        };
        var changes = new SettingChanges();
        changes.Add("enabled", before.Enabled, after.Enabled);
        changes.Add("show_content", before.ShowContent, after.ShowContent);
        changes.Add("tenant_override", before.TenantOverride, after.TenantOverride);
        changes.Add("selector_override", before.SelectorOverride, after.SelectorOverride);
        return new PlannedSettings(
            "inspection", "inspection", changes, [],
            token => inspection.CheckAsync(projectKey, after, token), token => inspection.PutAsync(projectKey, after, token), null);
    }
}
