using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Integrations;
using ShipLean.Application.Plans;
using ShipLean.Contracts;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Holidays;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts.Usage;
using ShipLean.Contracts.WorkItems;
using ShipLean.Core;

namespace ShipLean.Application.Features.ProjectSettings;

public sealed partial class ProjectSettingsService
{
    private const decimal LargestOverride = 999999.99m;
    private const int LockedKeysNamed = 10;
    private const string FindingsNameTaken = "Another project already collects findings for this app name.";

    // Saves every section or none. attemptedKey is the key the body carried, if any: it must equal the current key, because
    // a key is chosen at creation and never changes. Throws ApiException.Validation (blank name, no working day, a key
    // change, a bad forecast, a member listed twice, no admin left, or what IStateCatalog.ApplyAsync refuses),
    // ApiException.NotFound (a member email nobody has exactly, an unknown state), ApiException.Conflict (an item
    // changed while its state was being removed) and ApiException.StateLocked (an agent works on an item in a removed state).
    public async Task<SettingsSaveResult> SaveAsync(Guid projectId, ProjectSettingsPut put, string? attemptedKey, CancellationToken cancellationToken = default)
    {
        var current = await ReadProjectAsync(projectId, cancellationToken);
        if (put?.General is null || put.Members is null || put.Sprints is null || put.States is null || put.Members.Any(m => m is null))
        {
            throw ApiException.Validation("The settings need General, Members, Sprints and States.");
        }

        if (attemptedKey is not null && attemptedKey != current.Key)
        {
            throw ApiException.Validation("A project's key never changes.");
        }

        return await SaveCheckedAsync(projectId, current, new ProjectSettingsChange(put.General, put.Sprints, put.States), put.Members, UsageSurface.Web, cancellationToken);
    }

    public async Task<ProjectSettingsDto> SaveAsync(Guid projectId, ProjectSettingsChange change, UsageSurface surface, CancellationToken cancellationToken = default)
        => (await SaveCheckedAsync(projectId, await ReadProjectAsync(projectId, cancellationToken), change, null, surface, cancellationToken)).Settings;

    // The save's own checks, then the ones it makes inside its transaction, on one that is rolled back.
    public async Task CheckAsync(Guid projectId, ProjectSettingsChange change, CancellationToken cancellationToken = default)
    {
        var ready = await PrepareAsync(projectId, await ReadProjectAsync(projectId, cancellationToken), change, null, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await RefuseRepoChangeWhileIntakeOnAsync(transaction, projectId, ready.Change.General.RepoUrl, cancellationToken);
        await RefuseTurningSprintsOffAsync(transaction, projectId, ready.Change.General.SprintsEnabled, cancellationToken);
        var (inserts, others) = InTwoSteps(ready.Change.States);
        await states.ApplyAsync(projectId, inserts, transaction, cancellationToken);
        await states.ApplyAsync(projectId, others, transaction, cancellationToken);
        await transaction.RollbackAsync(cancellationToken);
    }

    // The change with every kept field filled in (but an estimate unit left out or unchanged stays out, so it is not written), the members to
    // write (null leaves them as they are), and the items to patch: those moving out of removed states and, when this save
    // switches the project to tokens, those with a ctx: tag.
    private sealed record ReadyChange(ProjectSettingsChange Change, List<(Guid UserId, ProjectRole Role)>? Members, StateMoves Moves, bool SwitchesToTokens);

    private async Task<ReadyChange> PrepareAsync(Guid projectId, ProjectRow current, ProjectSettingsChange change, IReadOnlyList<MemberPut>? members, CancellationToken cancellationToken)
    {
        var general = await CheckHolidayCountryAsync(await CheckRitualsAsync(await CheckAgentAsync(CheckDesignReview(KeepUnprovided(CheckGeneral(change.General), current), current), current.AgentConnectionId, cancellationToken), current, cancellationToken), current.HolidayCountry, cancellationToken);
        general = await CheckFindingsAsync(projectId, general, current, cancellationToken);
        CheckForecast(change.Sprints);
        // A unit the project already has is left out, so a save that repeats it can't undo a switch committed since the read.
        var sprints = change.Sprints with
        {
            SprintNaming = change.Sprints.SprintNaming ?? current.Forecast.SprintNaming,
            EstimateUnit = change.Sprints.EstimateUnit == current.EstimateUnit ? null : change.Sprints.EstimateUnit,
        };
        var resolved = members is null ? null : await ResolveMembersAsync(members, cancellationToken);
        var toTokens = sprints.EstimateUnit == EstimateUnit.Tokens;
        var moves = await PlanMovesAsync(projectId, change.States, cancellationToken);
        if (toTokens)
        {
            moves = moves with { Patches = await WithEstimatesAsync(projectId, moves.Patches, cancellationToken) };
        }

        return new ReadyChange(new ProjectSettingsChange(general, sprints, change.States), resolved, moves, toTokens);
    }

    private async Task<SettingsSaveResult> SaveCheckedAsync(
        Guid projectId, ProjectRow current, ProjectSettingsChange change, IReadOnlyList<MemberPut>? members, UsageSurface surface, CancellationToken cancellationToken)
    {
        var ready = await PrepareAsync(projectId, current, change, members, cancellationToken);
        var general = ready.Change.General;
        var capacityInputsChanged = string.Join(',', general.WorkingDays) != current.WorkingDays || general.HolidayCountry != current.HolidayCountry;
        // A token project's capacity is not kept up to date, so going back to points brings it up to date.
        var backToPoints = ready.Change.Sprints.EstimateUnit == EstimateUnit.Points;
        var saved = await SaveAllAsync(projectId, ready, capacityInputsChanged || backToPoints, cancellationToken);
        if (general.HolidayCountry is { } country && country != current.HolidayCountry)
        {
            // Only marks the country tracked and queues its refresh for the background job: the save never waits on the feed.
            // The settings are already committed, so a failure here must not fail the save: the daily job tracks every country a project uses.
            try
            {
                await holidays.TrackAsync(country, cancellationToken);
            }
            catch (Exception failed) when (failed is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(failed, "Tracking the holiday country {Country} of project {ProjectId} failed after the save; the daily refresh will pick it up", country, projectId);
            }
        }

        if (general.MeetingsEnabled != current.MeetingsEnabled)
        {
            TrackMeetingsSetting(projectId, general.MeetingsEnabled ?? current.MeetingsEnabled, surface);
        }

        if (general.DesignEnabled != current.DesignEnabled)
        {
            TrackDesignSetting(projectId, general.DesignEnabled ?? current.DesignEnabled, surface);
        }

        if (general.DesignReviewEnabled != current.DesignReviewEnabled)
        {
            TrackDesignReviewSetting(projectId, general.DesignReviewEnabled ?? current.DesignReviewEnabled, surface);
        }

        if (general.RitualsEnabled != current.RitualsEnabled)
        {
            TrackRitualsSetting(projectId, general.RitualsEnabled ?? current.RitualsEnabled, surface);
        }

        if (general.SprintsEnabled != current.SprintsEnabled)
        {
            TrackSprintsSetting(projectId, general.SprintsEnabled ?? current.SprintsEnabled, surface);
        }

        if (general.FindingsEnabled != current.FindingsEnabled)
        {
            TrackFindingsSetting(projectId, general.FindingsEnabled ?? current.FindingsEnabled, surface);
        }

        if (!general.UiSourceFolders!.SequenceEqual(current.UiSourceFolders, StringComparer.Ordinal))
        {
            TrackUiSourceFoldersSetting(projectId, general.UiSourceFolders!.Count, surface);
        }

        if (ready.Change.Sprints.EstimateUnit is { } unit)
        {
            TrackEstimateUnitSetting(projectId, unit, surface);
        }

        return saved;
    }

    private void TrackEstimateUnitSetting(Guid projectId, EstimateUnit unit, UsageSurface surface)
        => usage.Track(new UsageEvent(
            UsageEventNames.EstimateUnitSettingChanged, surface, UsageActor.ForUser(currentUser.Id), projectId, 1, UsageOutcome.Ok, null, null,
            surface == UsageSurface.Mcp ? "tool:update_project_settings" : "api:ProjectSettings.Put", clock.GetUtcNow(), new Dictionary<string, object> { [UsageProps.To] = unit == EstimateUnit.Tokens ? "tokens" : "points" }));

    private void TrackUiSourceFoldersSetting(Guid projectId, int folders, UsageSurface surface)
        => usage.Track(new UsageEvent(
            UsageEventNames.UiSourceFoldersSettingChanged, surface, UsageActor.ForUser(currentUser.Id), projectId, 1, UsageOutcome.Ok, null, null,
            surface == UsageSurface.Mcp ? "tool:update_project_settings" : "api:ProjectSettings.Put", clock.GetUtcNow(), new Dictionary<string, object> { [UsageProps.Count] = folders }));

    private void TrackFindingsSetting(Guid projectId, bool enabled, UsageSurface surface)
        => usage.Track(new UsageEvent(
            UsageEventNames.FindingsSettingChanged, surface, UsageActor.ForUser(currentUser.Id), projectId, 1, UsageOutcome.Ok, null, null,
            surface == UsageSurface.Mcp ? "tool:update_project_settings" : "api:ProjectSettings.Put", clock.GetUtcNow(), new Dictionary<string, object> { [UsageProps.Enabled] = enabled }));

    private void TrackRitualsSetting(Guid projectId, bool enabled, UsageSurface surface)
        => usage.Track(new UsageEvent(
            UsageEventNames.RitualsSettingChanged, surface, UsageActor.ForUser(currentUser.Id), projectId, 1, UsageOutcome.Ok, null, null,
            surface == UsageSurface.Mcp ? "tool:update_project_settings" : "api:ProjectSettings.Put", clock.GetUtcNow(), new Dictionary<string, object> { [UsageProps.Enabled] = enabled }));

    private void TrackDesignReviewSetting(Guid projectId, bool enabled, UsageSurface surface)
        => usage.Track(new UsageEvent(
            UsageEventNames.DesignReviewSettingChanged, surface, UsageActor.ForUser(currentUser.Id), projectId, 1, UsageOutcome.Ok, null, null,
            surface == UsageSurface.Mcp ? "tool:update_project_settings" : "api:ProjectSettings.Put", clock.GetUtcNow(), new Dictionary<string, object> { [UsageProps.Enabled] = enabled }));

    private void TrackDesignSetting(Guid projectId, bool enabled, UsageSurface surface)
        => usage.Track(new UsageEvent(
            UsageEventNames.DesignSettingChanged, surface, UsageActor.ForUser(currentUser.Id), projectId, 1, UsageOutcome.Ok, null, null,
            surface == UsageSurface.Mcp ? "tool:update_project_settings" : "api:ProjectSettings.Put", clock.GetUtcNow(), new Dictionary<string, object> { [UsageProps.Enabled] = enabled }));

    private void TrackMeetingsSetting(Guid projectId, bool enabled, UsageSurface surface)
        => usage.Track(new UsageEvent(
            UsageEventNames.MeetingsSettingChanged, surface, UsageActor.ForUser(currentUser.Id), projectId, 1, UsageOutcome.Ok, null, null,
            surface == UsageSurface.Mcp ? "tool:update_project_settings" : "api:ProjectSettings.Put", clock.GetUtcNow(), new Dictionary<string, object> { [UsageProps.Enabled] = enabled }));

    private void TrackSprintsSetting(Guid projectId, bool enabled, UsageSurface surface)
        => usage.Track(new UsageEvent(
            UsageEventNames.SprintsSettingChanged, surface, UsageActor.ForUser(currentUser.Id), projectId, 1, UsageOutcome.Ok, null, null,
            surface == UsageSurface.Mcp ? "tool:update_project_settings" : "api:ProjectSettings.Put", clock.GetUtcNow(), new Dictionary<string, object> { [UsageProps.Enabled] = enabled }));

    // The added states under temporary names (their ids), then every other change, which gives them their real names.
    private static (StateChanges Inserts, StateChanges Others) InTwoSteps(StateChanges changes)
    {
        var added = changes.Add ?? [];
        return (
            new StateChanges([.. added.Select(a => a with { Name = a.Id.ToString() })], [], [], []),
            changes with { Add = [], Update = [.. changes.Update ?? [], .. added.Select(a => new StateUpdate(a.Id, a.Name, a.Category))] });
    }

    // One transaction, the work item store's. Items can only move into a state that exists, and the store runs its patches
    // before the InTransaction hook: so the states added in this save are inserted first, in BeforePatch, under temporary
    // names (their ids), and the hook gives them their real names with the other state changes. BeforePatch, which runs with
    // the items locked, first refuses the save when an agent holds one of them. A failure anywhere rolls everything back, so
    // the same body can be sent again.
    private async Task<SettingsSaveResult> SaveAllAsync(Guid projectId, ReadyChange ready, bool recomputeCapacity, CancellationToken cancellationToken)
    {
        var ((general, sprints, changes), members, moves, toTokens) = ready;
        var (inserts, stateChanges) = InTwoSteps(changes);
        IReadOnlyList<Guid> removedUsers = [];
        IReadOnlyList<Guid> recomputed = [];
        IReadOnlyList<(Guid BoardId, IReadOnlyList<string> Sections)> touchedBoards = [];
        var options = new WriteOptions(
            async (transaction, token) =>
            {
                await RefuseRepoChangeWhileIntakeOnAsync(transaction, projectId, general.RepoUrl, token);
                await RefuseTurningSprintsOffAsync(transaction, projectId, general.SprintsEnabled, token);
                await WriteProjectAsync(transaction, projectId, general, sprints, token);
                if (recomputeCapacity)
                {
                    // After the project row is written: the recompute reads working days and country inside this transaction.
                    recomputed = await capacity.RecomputeAsync(projectId, transaction, cancellationToken: token);
                }

                removedUsers = members is null ? [] : await WriteMembersAsync(transaction, projectId, members, token);
                await RefuseLateItemsAsync(transaction, stateChanges, moves, token);
                if (toTokens)
                {
                    await RefuseLateTagsAsync(transaction, projectId, token);
                }

                await states.ApplyAsync(projectId, stateChanges, transaction, token);
                touchedBoards = await BoardMappingRepair.RunAsync(transaction, projectId, moves.Targets, token);
            },
            RevisionOrigin.User,
            async (transaction, token) =>
            {
                await RefuseLockedItemsAsync(transaction, moves, token);
                if (inserts.Add.Count > 0)
                {
                    await states.ApplyAsync(projectId, inserts, transaction, token);
                }
            })
        { Bulk = true };
        WriteManyOutcome outcome;
        try
        {
            outcome = await workItems.PatchManyAsync(moves.Patches, options, cancellationToken);
        }
        catch (PostgresException taken) when (taken.SqlState == PostgresErrorCodes.UniqueViolation && taken.ConstraintName == "ux_project_findings_app_name")
        {
            throw FindingsAppName.Refused(FindingsNameTaken);
        }

        if (outcome.Conflicts is { Count: > 0 } stale)
        {
            throw ApiException.Conflict($"These items changed since the settings were loaded: {string.Join(", ", stale.Select(c => c.Current.Key))}. Nothing was saved.");
        }

        await events.PublishAsync(new ProjectChanged(projectId));
        foreach (var sprintId in recomputed)
        {
            await events.PublishAsync(new SprintChanged(projectId, sprintId));
        }

        if (HasStateChanges(changes))
        {
            await events.PublishAsync(new StatesChanged(projectId));
        }

        foreach (var (boardId, sections) in touchedBoards)
        {
            await events.PublishAsync(new BoardSettingsChanged(projectId, boardId, sections));
        }

        return new SettingsSaveResult(await GetAsync(projectId, cancellationToken), removedUsers);
    }

    // While GitHub issue intake is on, the repository it stored is the one issues are matched to: repo_url may be respelled but not pointed elsewhere.
    // Inside the write transaction, after the project-row lock the intake PUT takes too, so intake cannot be turned on between this check and the write.
    private static async Task RefuseRepoChangeWhileIntakeOnAsync(DbTransaction transaction, Guid projectId, string? wanted, CancellationToken cancellationToken)
    {
        var saved = await transaction.Connection!.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT COALESCE(repo_url, '') FROM project WHERE id = @projectId FOR NO KEY UPDATE", new { projectId }, transaction, cancellationToken: cancellationToken));
        if (saved is null || (wanted ?? string.Empty) == saved)
        {
            return;
        }

        var repository = await transaction.Connection!.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            "SELECT repository FROM project_issue_intake WHERE project_id = @projectId AND enabled", new { projectId }, transaction, cancellationToken: cancellationToken));
        if (repository is not null && !string.Equals(GitHubRepositoryName.FromRepoUrl(wanted), repository, StringComparison.OrdinalIgnoreCase))
        {
            throw ApiException.IntakeOn("Turn GitHub issue intake off before changing the repository.");
        }
    }

    // Started sprints nobody has closed that are still running by their dates, or still hold what closing them would ask
    // about. Not the current sprint rule: closing sets the end date to today, so that rule still matches a sprint closed today.
    private const string SprintsToCloseSql =
        """
        SELECT s.id, s.name, s.end_date >= @today AS running
        FROM sprint s
        WHERE s.project_id = @projectId AND s.archived_at IS NULL AND s.start_date <= @today AND s.rollover_status IS DISTINCT FROM 'decided'
          AND (s.end_date >= @today OR EXISTS (
                SELECT 1 FROM work_item w JOIN state st ON st.id = w.state_id
                WHERE w.sprint_id = s.id AND w.type = ANY(@storyLevel) AND st.category NOT IN ('completed', 'removed')))
        ORDER BY s.start_date, s.name
        """;

    private sealed record SprintToCloseRow(Guid Id, string Name, bool Running);

    // Oldest first, the order to close them in.
    public async Task<IReadOnlyList<SprintToCloseDto>> SprintsToCloseAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return [.. (await SprintRowsToCloseAsync(connection, null, projectId, cancellationToken)).Select(r => new SprintToCloseDto(
            r.Id, r.Name, r.Running ? SprintStatus.Current : SprintStatus.Past))];
    }

    private Task<IEnumerable<SprintToCloseRow>> SprintRowsToCloseAsync(DbConnection connection, DbTransaction? transaction, Guid projectId, CancellationToken cancellationToken)
        => connection.QueryAsync<SprintToCloseRow>(new CommandDefinition(
            SprintsToCloseSql, new { projectId, today = SprintLabels.Today(clock), storyLevel = WorkItemTypeRules.StoryLevelDb }, transaction, cancellationToken: cancellationToken));

    // Only the switch from on to off is checked: a project that already has sprints off saves whatever its sprints hold.
    // Inside the write transaction, after the project-row lock the repo check takes.
    private async Task RefuseTurningSprintsOffAsync(DbTransaction transaction, Guid projectId, bool? wanted, CancellationToken cancellationToken)
    {
        if (wanted != false || !await transaction.Connection!.ExecuteScalarAsync<bool>(new CommandDefinition(
                "SELECT sprints_enabled FROM project WHERE id = @projectId", new { projectId }, transaction, cancellationToken: cancellationToken)))
        {
            return;
        }

        if ((await SprintRowsToCloseAsync(transaction.Connection!, transaction, projectId, cancellationToken)).FirstOrDefault() is { } oldest)
        {
            var why = oldest.Running ? "is still running" : "still has unfinished work";
            throw ApiException.Conflict($"{oldest.Name} {why}. Close it, then turn sprints off.", "sprintsEnabled");
        }
    }

    private static bool HasStateChanges(StateChanges changes)
        => changes.Add?.Count > 0 || changes.Update?.Count > 0 || changes.Reorder?.Count > 0 || changes.Remove?.Count > 0;

    private static ProjectGeneralPut CheckGeneral(ProjectGeneralPut general)
    {
        var days = general.WorkingDays?.Distinct().Order().ToArray() ?? [];
        CheckWeights(general.BugSeverityWeights);
        if (string.IsNullOrWhiteSpace(general.Name))
        {
            throw ApiException.Validation("A project needs a name.");
        }

        if (days.Length == 0 || days.Any(d => d is < 1 or > 7))
        {
            throw ApiException.Validation("A project needs at least one working day, Monday (1) to Sunday (7).");
        }

        return new ProjectGeneralPut(
            general.Name.Trim(), general.Description ?? string.Empty, days, general.AgentConnectionId, ProjectAgentRules.RepoUrl(general.RepoUrl), ProjectAgentRules.BaseBranch(general.RepoBaseBranch), general.HolidayCountry, general.Provided, general.BugSeverityWeights, general.MeetingsEnabled, general.DesignEnabled, general.DesignReviewEnabled, general.RitualsEnabled, general.SprintsEnabled, general.UiSourceFolders is { } folders ? ProjectAgentRules.UiSourceFolders(folders) : null, general.FindingsEnabled, general.FindingsAppName);
    }

    // Design review needs Design on: turning it on while Design is off is refused. A review switch left on when Design is turned off stays saved but inert.
    private static ProjectGeneralPut CheckDesignReview(ProjectGeneralPut general, ProjectRow current)
        => general is { DesignReviewEnabled: true, DesignEnabled: false } && !current.DesignReviewEnabled
            ? throw ApiException.Validation("Turn Design on before turning design review on.", "designReviewEnabled")
            : general;

    // Rituals need a live agent connection to turn on: the project's, as saved with this body (not archived). A switch already on stays on when the connection is gone.
    private async Task<ProjectGeneralPut> CheckRitualsAsync(ProjectGeneralPut general, ProjectRow current, CancellationToken cancellationToken)
    {
        if (general.RitualsEnabled != true || current.RitualsEnabled)
        {
            return general;
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var live = general.AgentConnectionId is { } id && await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM agent_connection WHERE id = @id AND archived_at IS NULL)", new { id }, cancellationToken: cancellationToken));
        return live ? general : throw ApiException.Validation("Rituals need an agent connection. Pick one first.", "ritualsEnabled");
    }

    // One app name has one project with Findings on. This answers a check and most saves; ux_project_findings_app_name
    // settles two saves at once.
    private async Task<ProjectGeneralPut> CheckFindingsAsync(Guid projectId, ProjectGeneralPut general, ProjectRow current, CancellationToken cancellationToken)
    {
        var enabled = general.FindingsEnabled == true;
        var name = FindingsAppName.AsSaved(general.FindingsAppName, current.FindingsAppName, enabled, general.Name);
        if (enabled)
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            var taken = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
                "SELECT EXISTS (SELECT 1 FROM project WHERE id <> @projectId AND findings_enabled AND lower(findings_app_name) = lower(@name))",
                new { projectId, name }, cancellationToken: cancellationToken));
            if (taken)
            {
                throw FindingsAppName.Refused(FindingsNameTaken);
            }
        }

        return general with { FindingsAppName = name };
    }

    // Exactly the severities 1 (critical) to 4 (low), each a positive whole number: Inspection's weighted count reads all four.
    private static void CheckWeights(IReadOnlyDictionary<int, int>? weights)
    {
        if (weights is null)
        {
            return;
        }

        if (weights.Count != 4 || !Enumerable.Range(1, 4).All(weights.ContainsKey))
        {
            throw ApiException.Validation("Give a weight for each severity, 1 to 4.", "bugSeverityWeights");
        }

        if (weights.Values.Any(w => w < 1))
        {
            throw ApiException.Validation("A severity weight is a whole number of at least 1.", "bugSeverityWeights");
        }
    }

    // An agent field the body left out keeps its saved value (already valid, so it is not checked again).
    private static ProjectGeneralPut KeepUnprovided(ProjectGeneralPut general, ProjectRow current)
        => general with
        {
            AgentConnectionId = general.Provided.HasFlag(ProvidedAgentFields.Connection) ? general.AgentConnectionId : current.AgentConnectionId,
            RepoUrl = general.Provided.HasFlag(ProvidedAgentFields.RepoUrl) ? general.RepoUrl : current.RepoUrl,
            RepoBaseBranch = general.Provided.HasFlag(ProvidedAgentFields.RepoBaseBranch) ? general.RepoBaseBranch : current.RepoBaseBranch,
            HolidayCountry = general.Provided.HasFlag(ProvidedAgentFields.HolidayCountry) ? general.HolidayCountry : current.HolidayCountry,
            Provided = ProvidedAgentFields.All,
            BugSeverityWeights = general.BugSeverityWeights ?? current.Weights,
            MeetingsEnabled = general.MeetingsEnabled ?? current.MeetingsEnabled,
            DesignEnabled = general.DesignEnabled ?? current.DesignEnabled,
            DesignReviewEnabled = general.DesignReviewEnabled ?? current.DesignReviewEnabled,
            RitualsEnabled = general.RitualsEnabled ?? current.RitualsEnabled,
            SprintsEnabled = general.SprintsEnabled ?? current.SprintsEnabled,
            FindingsEnabled = general.FindingsEnabled ?? current.FindingsEnabled,
            UiSourceFolders = general.UiSourceFolders ?? current.UiSourceFolders,
        };

    // A connection can be picked only while it is not archived; keeping the one already chosen is always allowed.
    private async Task<ProjectGeneralPut> CheckAgentAsync(ProjectGeneralPut general, Guid? saved, CancellationToken cancellationToken)
    {
        if (general.AgentConnectionId is not { } id || id == saved)
        {
            return general;
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var live = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM agent_connection WHERE id = @id AND archived_at IS NULL)", new { id }, cancellationToken: cancellationToken));
        return live ? general : throw ApiException.Validation("Pick an agent connection that is not archived.", "agentConnectionId");
    }

    // A blank country is None. Anything else must be a country the feed has listed (the column references holiday_country); keeping
    // the saved one is always allowed.
    private async Task<ProjectGeneralPut> CheckHolidayCountryAsync(ProjectGeneralPut general, string? saved, CancellationToken cancellationToken)
    {
        var code = string.IsNullOrWhiteSpace(general.HolidayCountry) ? null : general.HolidayCountry.Trim().ToUpperInvariant();
        if (code is not null && code != saved && !(await holidays.CountriesAsync(cancellationToken)).Any(c => c.Code == code))
        {
            throw ApiException.Validation("Pick a country from the list.", "holidayCountry");
        }

        return general with { HolidayCountry = code };
    }

    private static void CheckForecast(ProjectForecastSettings forecast)
    {
        if (forecast.VelocityWindow < 1)
        {
            throw ApiException.Validation("The velocity window is at least one sprint.");
        }

        if (forecast.SprintNaming is { } naming && !Enum.IsDefined(naming))
        {
            throw ApiException.Validation("Pick a sprint naming convention from the list.", "sprintNaming");
        }

        if (forecast.EstimateUnit is { } unit && !Enum.IsDefined(unit))
        {
            throw ApiException.Validation("Estimates are in points or tokens.", "estimateUnit");
        }

        if (forecast.VelocityOverride is { } points && (points is < 0 or > LargestOverride || decimal.Round(points, 2) != points))
        {
            throw ApiException.Validation("The velocity override is zero or more points, with at most two decimal places.");
        }
    }

    // Exact full emails only: a partial email finds nobody.
    private async Task<List<(Guid UserId, ProjectRole Role)>> ResolveMembersAsync(IReadOnlyList<MemberPut> put, CancellationToken cancellationToken)
    {
        var members = new List<(Guid UserId, ProjectRole Role)>();
        foreach (var member in put)
        {
            if (string.IsNullOrWhiteSpace(member.Email) || !Enum.IsDefined(member.Role))
            {
                throw ApiException.Validation("Every member needs an email and a role.");
            }

            var user = await users.FindByEmailAsync(member.Email, cancellationToken)
                ?? throw ApiException.NotFound($"There is no user with the email {member.Email.Trim()}.");
            members.Add((user.Id, member.Role));
        }

        if (members.Select(m => m.UserId).Distinct().Count() != members.Count)
        {
            throw ApiException.Validation("A member can only be listed once.");
        }

        if (members.All(m => m.Role != ProjectRole.Admin))
        {
            throw ApiException.Validation("A project needs at least one admin.");
        }

        return members;
    }

    // The items in each removed state move to its target through the work item store, so each gets a revision.
    private async Task<StateMoves> PlanMovesAsync(Guid projectId, StateChanges changes, CancellationToken cancellationToken)
    {
        var removes = changes.Remove ?? [];
        if (removes.Count == 0)
        {
            return new StateMoves([], new Dictionary<Guid, Guid>());
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var live = (await connection.QueryAsync<(Guid Id, string Type)>(new CommandDefinition(
            "SELECT id, type FROM state WHERE project_id = @projectId AND archived_at IS NULL", new { projectId }, cancellationToken: cancellationToken))).ToDictionary(s => s.Id, s => Enum.Parse<WorkItemTypeId>(s.Type, ignoreCase: true));
        var fresh = (changes.Add ?? []).ToDictionary(a => a.Id, a => a.Type);
        foreach (var remove in removes)
        {
            if (!live.TryGetValue(remove.StateId, out var type) || !(live.TryGetValue(remove.TargetStateId, out var targetType) || fresh.TryGetValue(remove.TargetStateId, out targetType)))
            {
                throw ApiException.NotFound("There is no such state.");
            }

            if (type != targetType || remove.StateId == remove.TargetStateId || removes.Any(r => r.StateId == remove.TargetStateId))
            {
                throw ApiException.Validation("Items must move to another state of the same type.");
            }
        }

        var targets = removes.ToDictionary(r => r.StateId, r => r.TargetStateId);
        var items = await connection.QueryAsync<(Guid Id, int Revision, Guid StateId)>(new CommandDefinition(
            "SELECT id, revision, state_id AS stateId FROM work_item WHERE project_id = @projectId AND state_id = ANY(@ids) ORDER BY id",
            new { projectId, ids = targets.Keys.ToArray() }, cancellationToken: cancellationToken));
        return new StateMoves(
            [.. items.Select(i => (i.Id, new WorkItemPatch(i.Revision, new WorkItemChanges { State = new FieldSet<Guid>(targets[i.StateId]) })))],
            targets);
    }

    // Every item with a well-formed ctx: tag, in the items it already patches or in a patch of its own: the tag goes, and it
    // becomes the estimate of an item that has none. One patch per item, so it gets one revision.
    private async Task<IReadOnlyList<(Guid Id, WorkItemPatch Patch)>> WithEstimatesAsync(
        Guid projectId, IReadOnlyList<(Guid Id, WorkItemPatch Patch)> moves, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var patches = moves.ToDictionary(m => m.Id, m => m.Patch);
        foreach (var item in await ContextTaggedAsync(connection, null, projectId, cancellationToken))
        {
            var patch = patches.GetValueOrDefault(item.Id) ?? new WorkItemPatch(item.Revision, new WorkItemChanges());
            patches[item.Id] = patch with
            {
                Changes = patch.Changes with
                {
                    Tags = new FieldSet<IReadOnlyList<string>>([.. item.Tags.Where(tag => ContextK(tag) is null)]),
                    EstimateTokens = item.Estimate is null ? new FieldSet<long?>(PlanTags.Parse(item.Tags).ContextK * 1000L) : null,
                },
            };
        }

        return [.. patches.Select(p => (p.Key, p.Value))];
    }

    // An item tagged after the plan was read is in no patch: refuse the whole save, as a late item in a removed state is.
    private static async Task RefuseLateTagsAsync(DbTransaction transaction, Guid projectId, CancellationToken cancellationToken)
    {
        if ((await ContextTaggedAsync(transaction.Connection!, transaction, projectId, cancellationToken)).Count > 0)
        {
            throw ApiException.Conflict("Items changed while you were switching the estimates; reload and try again. Nothing was saved.");
        }
    }

    private sealed record TaggedItem(Guid Id, int Revision, string[] Tags, long? Estimate);

    // PlanTags says what a ctx: tag is; the SQL only narrows the rows it reads.
    private static async Task<IReadOnlyList<TaggedItem>> ContextTaggedAsync(
        DbConnection connection, DbTransaction? transaction, Guid projectId, CancellationToken cancellationToken)
    {
        var rows = await connection.QueryAsync<(Guid Id, int Revision, string[] Tags, long? Estimate)>(new CommandDefinition(
            "SELECT id, revision, tags, estimate_tokens FROM work_item w WHERE project_id = @projectId AND EXISTS (SELECT 1 FROM unnest(w.tags) tag WHERE tag LIKE @prefix) ORDER BY id",
            new { projectId, prefix = PlanTags.Context + "%" }, transaction, cancellationToken: cancellationToken));
        return [.. rows.Where(r => PlanTags.Parse(r.Tags).ContextK is not null).Select(r => new TaggedItem(r.Id, r.Revision, r.Tags, r.Estimate))];
    }

    private static int? ContextK(string tag) => PlanTags.Parse([tag]).ContextK;

    // An item whose state an agent holds can't be moved out of a removed state: the whole save is refused, naming the items.
    private async Task RefuseLockedItemsAsync(DbTransaction transaction, StateMoves moves, CancellationToken cancellationToken)
    {
        var held = await stateLocks.HeldAsync([.. moves.Patches.Select(p => p.Id)], transaction, cancellationToken);
        if (held.Count == 0)
        {
            return;
        }

        // Shorter first, so SHIP-9 comes before SHIP-10.
        var keys = held.Values.Select(h => h.Key).OrderBy(k => k.Length).ThenBy(k => k, StringComparer.Ordinal).ToList();
        var named = string.Join(", ", keys.Take(LockedKeysNamed));
        if (keys.Count > LockedKeysNamed)
        {
            named = $"{named} and {keys.Count - LockedKeysNamed} more";
        }

        var locked = keys.Count == 1 ? "is locked while an agent works on it" : "are locked while an agent works on them";
        throw ApiException.StateLocked($"{named} {locked}. Nothing was saved.");
    }

    // An item that entered a removed state after the plan was read is in no patch, so it would reach the catalog's plain-SQL
    // fallback with no revision or event. Lock whatever is left in the removed states and refuse the whole save.
    private static async Task RefuseLateItemsAsync(DbTransaction transaction, StateChanges changes, StateMoves moves, CancellationToken cancellationToken)
    {
        var removed = (changes.Remove ?? []).Select(r => r.StateId).ToArray();
        if (removed.Length == 0)
        {
            return;
        }

        // A patch that only turns a ctx: tag into an estimate leaves the item where it is, so it does not count.
        var planned = moves.Patches.Where(p => p.Patch.Changes.State is not null).Select(p => p.Id).ToArray();
        var late = await transaction.Connection!.QueryAsync<Guid>(new CommandDefinition(
            "SELECT id FROM work_item WHERE state_id = ANY(@removed) AND NOT (id = ANY(@planned)) ORDER BY id FOR UPDATE",
            new { removed, planned }, transaction, cancellationToken: cancellationToken));
        if (late.Any())
        {
            throw ApiException.Conflict("Items changed while you were editing the states; reload and try again. Nothing was saved.");
        }
    }

    private async Task WriteProjectAsync(DbTransaction transaction, Guid projectId, ProjectGeneralPut general, ProjectForecastSettings forecast, CancellationToken cancellationToken)
    {
        var updated = await transaction.Connection!.ExecuteAsync(new CommandDefinition(
            """
            UPDATE project SET name = @name, description = @description, working_days = @days::smallint[],
                               velocity_window = @window, velocity_override = @override, sprint_naming = @naming, estimate_unit = COALESCE(@unit, estimate_unit), updated_at = @now,
                               agent_connection_id = @agentConnectionId, repo_url = @repoUrl, repo_base_branch = @repoBaseBranch, holiday_country = @holidayCountry::char(2),
                               bug_severity_weights = @weights::jsonb, meetings_enabled = @meetingsEnabled, design_enabled = @designEnabled, design_review_enabled = @designReviewEnabled, rituals_enabled = @ritualsEnabled, sprints_enabled = @sprintsEnabled,
                               findings_enabled = @findingsEnabled, findings_app_name = @findingsAppName,
                               ui_source_folders = @uiSourceFolders
            WHERE id = @projectId
            """,
            new { projectId, name = general.Name, description = general.Description, days = general.WorkingDays.ToArray(), window = forecast.VelocityWindow, @override = forecast.VelocityOverride,
                naming = forecast.SprintNaming == SprintNaming.YearQuarterNumber ? "yearQuarterNumber" : "number",
                unit = forecast.EstimateUnit?.ToString().ToLowerInvariant(),
                general.AgentConnectionId, general.RepoUrl, general.RepoBaseBranch, general.HolidayCountry, general.MeetingsEnabled, general.DesignEnabled, general.DesignReviewEnabled, general.RitualsEnabled, general.SprintsEnabled, general.FindingsEnabled, general.FindingsAppName, now = clock.GetUtcNow(),
                uiSourceFolders = general.UiSourceFolders!.ToArray(),
                weights = JsonSerializer.Serialize(general.BugSeverityWeights!.ToDictionary(w => w.Key.ToString(CultureInfo.InvariantCulture), w => w.Value)) },
            transaction, cancellationToken: cancellationToken));
        if (updated == 0)
        {
            throw ApiException.NotFound("There is no such project.");
        }
    }

    // The put is the whole list: a member left out is archived, never deleted, and re-adding revives the row.
    private async Task<IReadOnlyList<Guid>> WriteMembersAsync(DbTransaction transaction, Guid projectId, List<(Guid UserId, ProjectRole Role)> wanted, CancellationToken cancellationToken)
    {
        var connection = transaction.Connection!;
        var now = clock.GetUtcNow();
        var rows = (await connection.QueryAsync<(Guid UserId, string Role, bool Archived)>(new CommandDefinition(
            "SELECT user_id, role, archived_at IS NOT NULL AS archived FROM project_member WHERE project_id = @projectId",
            new { projectId }, transaction, cancellationToken: cancellationToken))).ToDictionary(r => r.UserId);
        foreach (var (userId, role) in wanted)
        {
            var text = role.ToString().ToLowerInvariant();
            if (!rows.TryGetValue(userId, out var row))
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    "INSERT INTO project_member (id, project_id, user_id, role, created_at, updated_at) VALUES (@id, @projectId, @userId, @role, @now, @now)",
                    new { id = Guid.CreateVersion7(), projectId, userId, role = text, now }, transaction, cancellationToken: cancellationToken));
            }
            else if (row.Archived || row.Role != text)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE project_member SET role = @role, archived_at = NULL, updated_at = @now WHERE project_id = @projectId AND user_id = @userId",
                    new { projectId, userId, role = text, now }, transaction, cancellationToken: cancellationToken));
            }
        }

        var keep = wanted.Select(w => w.UserId).ToHashSet();
        var removed = rows.Values.Where(r => !r.Archived && !keep.Contains(r.UserId)).Select(r => r.UserId).ToArray();
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE project_member SET archived_at = @now, updated_at = @now WHERE project_id = @projectId AND user_id = ANY(@removed)",
            new { projectId, removed, now }, transaction, cancellationToken: cancellationToken));
        return removed;
    }
}
