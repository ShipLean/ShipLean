using System.Text.Json;
using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Mcp.Settings;

// update_project_settings: a preview writes nothing, an apply saves what was previewed, and only a project admin gets that far.
[TestFixture]
public class UpdateProjectSettingsToolTests : SettingsToolFixture
{
    private const string Tool = "update_project_settings";
    private const string SprintsOffAutomatic =
        "Sprints are turned off for this project, so no sprint closes and demos.automatic can't be changed. Leave it out. To make demos on a schedule, use a ritual. To make one now, call create_feature_demo with a Feature's key.";

    private static string[] Fields(JsonElement result) => [.. result.GetProperty("changes").EnumerateArray().Select(c => c.GetProperty("field").GetString()!)];

    private static (string From, string To) Change(JsonElement result, string field)
    {
        var change = result.GetProperty("changes").EnumerateArray().Single(c => c.GetProperty("field").GetString() == field);
        return (change.GetProperty("from").GetString()!, change.GetProperty("to").GetString()!);
    }

    // Every row a settings save could write for the project, as text.
    private async Task<string> StoredAsync(ArrangedProject project)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<string>(
            """
            SELECT concat_ws(E'\n',
                (SELECT to_jsonb(p)::text FROM project p WHERE p.id = @id),
                (SELECT jsonb_agg(to_jsonb(s) ORDER BY s.id)::text FROM state s WHERE s.project_id = @id),
                (SELECT jsonb_agg(to_jsonb(m) ORDER BY m.id)::text FROM project_member m WHERE m.project_id = @id),
                (SELECT jsonb_agg(to_jsonb(i))::text FROM project_issue_intake i WHERE i.project_id = @id),
                (SELECT jsonb_agg(to_jsonb(d))::text FROM project_demo_settings d WHERE d.project_id = @id))
            """,
            new { id = project.Id });
    }

    private async Task<JsonElement> PreviewAndApplyAsync(ArrangedProject project, string arguments)
    {
        var before = await StoredAsync(project);
        var plan = await PlanAsync(Tool, project, arguments);
        (await StoredAsync(project)).ShouldBe(before);

        var applied = await OkAsync(Tool, project, arguments, plan: plan);

        applied.GetProperty("applied").GetBoolean().ShouldBeTrue();
        return applied;
    }

    // Mutation: ask for Member in place of Admin.
    [TestCase("""{"general":{"name":"Taken over"}}""")]
    [TestCase("""{"general":{"ui_source_folders":["web/src"]}}""")]
    [TestCase("""{"sprints":{"velocity_window":5}}""")]
    [TestCase("""{"states":{"add":[{"type":"story","name":"Review","category":"in_progress"}]}}""")]
    [TestCase("""{"issue_intake":{"max_rounds":2}}""")]
    [TestCase("""{"demos":{"environment":"docker compose up"}}""")]
    [TestCase("""{"brand":{"tokens":"--x: #fff;"}}""")]
    [TestCase("""{"inspection":{"enabled":true}}""")]
    public async Task Update_WhenNotAdmin_ShouldRefusePreviewAndApplyAndWriteNothing(string arguments)
    {
        var project = await ProjectAsync();
        var before = await StoredAsync(project);

        var preview = await CallAsync(Tool, project, arguments, TestUser.Priya);
        var apply = await CallAsync(Tool, project, arguments, TestUser.Priya, plan: "any plan");

        Error(preview).Code.ShouldBe(ApiErrorCodes.Forbidden);
        Error(apply).Code.ShouldBe(ApiErrorCodes.Forbidden);
        (await StoredAsync(project)).ShouldBe(before);
    }

    // A plan an admin previewed is no pass for someone who is not one.
    [Test]
    public async Task Update_WhenMemberHoldsAnAdminsPlan_ShouldRefuse()
    {
        var project = await ProjectAsync();
        const string arguments = """{"general":{"name":"Taken over"}}""";
        var plan = await PlanAsync(Tool, project, arguments);

        Error(await CallAsync(Tool, project, arguments, TestUser.Priya, plan)).Code.ShouldBe(ApiErrorCodes.Forbidden);
    }

    [Test]
    public async Task General_WhenApplied_ShouldSaveGivenFieldsAndKeepTheRest()
    {
        var project = await ProjectAsync();
        await OkAsync("project_settings", project, "{}");

        var applied = await PreviewAndApplyAsync(
            project, """{"general":{"name":"Renamed","working_days":[4,1,2,3],"bug_severity_weights":{"1":9},"repo_url":"https://github.com/example/app.git"}}""");

        Fields(applied).ShouldBe(["name", "working_days", "bug_severity_weights", "repo_url"]);
        Change(applied, "working_days").ShouldBe(("Mon, Tue, Wed, Thu, Fri", "Mon, Tue, Wed, Thu"));
        applied.GetProperty("notes").EnumerateArray().ShouldHaveSingleItem().GetString().ShouldNotBeNull().ShouldContain("capacity");
        var general = await SettingsAsync(project, "general");
        general.GetProperty("name").GetString().ShouldBe("Renamed");
        general.GetProperty("working_days").EnumerateArray().Select(d => d.GetInt32()).ShouldBe([1, 2, 3, 4]);
        general.GetProperty("bug_severity_weights").GetProperty("1").GetInt32().ShouldBe(9);
        general.GetProperty("bug_severity_weights").EnumerateObject().Count().ShouldBe(4);
        general.GetProperty("repo_url").GetString().ShouldBe("https://github.com/example/app.git");
    }

    [Test]
    public async Task General_WhenUiSourceFoldersGiven_ShouldReplaceThenClearThem()
    {
        var project = await ProjectAsync();

        var set = await PreviewAndApplyAsync(project, """{"general":{"ui_source_folders":["web/src/","mobile/src"]}}""");

        Change(set, "ui_source_folders").ShouldBe(("none", "web/src, mobile/src"));
        (await SettingsAsync(project, "general")).GetProperty("ui_source_folders").EnumerateArray().Select(f => f.GetString()).ShouldBe(["web/src", "mobile/src"]);

        var cleared = await PreviewAndApplyAsync(project, """{"general":{"ui_source_folders":[]}}""");

        Change(cleared, "ui_source_folders").ShouldBe(("web/src, mobile/src", "none"));
        (await SettingsAsync(project, "general")).GetProperty("ui_source_folders").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task General_WhenTextEmpty_ShouldClearIt()
    {
        var project = await ProjectAsync();
        await PreviewAndApplyAsync(project, """{"general":{"repo_url":"https://github.com/example/app.git"}}""");

        var applied = await PreviewAndApplyAsync(project, """{"general":{"repo_url":""}}""");

        Change(applied, "repo_url").ShouldBe(("https://github.com/example/app.git", "none"));
        (await SettingsAsync(project, "general")).GetProperty("repo_url").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task General_WhenAgentConnectionNamed_ShouldUseIt()
    {
        var project = await ProjectAsync();
        string name;
        await using (var database = await OpenDatabaseAsync())
        {
            name = $"Seeded relay {await AgentSessionSeeds.InsertConnectionAsync(database):N}";
        }

        await PreviewAndApplyAsync(project, $$$"""{"general":{"agent_connection":"{{{name}}}"}}""");

        (await SettingsAsync(project, "general")).GetProperty("agent_connection").GetString().ShouldBe(name);
    }

    // The same refusal the settings page gives, on the preview.
    [Test]
    public async Task General_WhenInvalid_ShouldRefuseThePreview()
    {
        var project = await ProjectAsync();

        Error(await CallAsync(Tool, project, """{"general":{"name":" "}}""")).Code.ShouldBe(ApiErrorCodes.Validation);
        Error(await CallAsync(Tool, project, """{"general":{"working_days":[8]}}""")).Code.ShouldBe(ApiErrorCodes.Validation);
    }

    // Mutation: send an empty member list with the document.
    [Test]
    public async Task General_WhenApplied_ShouldLeaveMembersAlone()
    {
        var project = await ProjectAsync();

        await PreviewAndApplyAsync(project, """{"general":{"name":"Renamed"}}""");

        (await SettingsAsync(project, "members")).EnumerateArray().Select(m => m.GetProperty("role").GetString()).ShouldBe(["admin", "member"], ignoreOrder: true);
    }

    [Test]
    public async Task Sprints_WhenOverrideSetThenNone_ShouldSetAndClearIt()
    {
        var project = await ProjectAsync();

        var set = await PreviewAndApplyAsync(project, """{"sprints":{"velocity_override":21.5,"sprint_naming":"year_quarter_number"}}""");
        Change(set, "velocity_override").ShouldBe(("none", "21.5"));
        Change(set, "sprint_naming").ShouldBe(("number", "year_quarter_number"));
        (await SettingsAsync(project, "sprints")).GetProperty("velocity_override").GetDecimal().ShouldBe(21.5m);

        await PreviewAndApplyAsync(project, """{"sprints":{"velocity_override":"none"}}""");
        (await SettingsAsync(project, "sprints")).GetProperty("velocity_override").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task States_WhenAddedRenamedAndRemoved_ShouldMoveItemsAndReorder()
    {
        var project = await ProjectAsync();
        Guid item;
        await using (var database = await OpenDatabaseAsync())
        {
            item = await new WorkItemBuilder(project.Id).WithState(project.State(WorkItemTypeId.Story, "Resolved")).InsertAsync(database);
        }

        var applied = await PreviewAndApplyAsync(
            project,
            """
            {"states":{
              "add":[{"type":"story","name":"In review","category":"resolved"}],
              "update":[{"type":"story","name":"Active","new_name":"Doing"}],
              "remove":[{"type":"story","name":"Resolved","move_items_to":"In review"}],
              "order":[{"type":"story","names":["New","Doing","In review","Closed","Removed"]}]}}
            """);

        applied.GetProperty("notes").EnumerateArray().Select(n => n.GetString()).ShouldBe(["Removing story state Resolved moves its 1 item to In review."]);
        (await SettingsAsync(project, "states")).EnumerateArray().Where(s => s.GetProperty("type").GetString() == "story").Select(s => s.GetProperty("name").GetString())
            .ShouldBe(["New", "Doing", "In review", "Closed", "Removed"]);
        await using var after = await OpenDatabaseAsync();
        (await after.QuerySingleAsync<string>("SELECT s.name FROM work_item w JOIN state s ON s.id = w.state_id WHERE w.id = @item", new { item })).ShouldBe("In review");
    }

    // An item that arrives in a state between the preview and the apply changes what the removal does, so the person sees it again.
    [Test]
    public async Task States_WhenRemovedStateGainsAnItemAfterPreview_ShouldRefuseTheSave()
    {
        var project = await ProjectAsync();
        const string arguments = """{"states":{"remove":[{"type":"story","name":"Resolved","move_items_to":"Active"}]}}""";
        var plan = await PlanAsync(Tool, project, arguments);
        await using (var database = await OpenDatabaseAsync())
        {
            await new WorkItemBuilder(project.Id).WithState(project.State(WorkItemTypeId.Story, "Resolved")).InsertAsync(database);
        }

        Error(await CallAsync(Tool, project, arguments, plan: plan)).Code.ShouldBe(ApiErrorCodes.Conflict);
        (await SettingsAsync(project, "states")).EnumerateArray().Count(s => s.GetProperty("name").GetString() == "Resolved" && s.GetProperty("type").GetString() == "story").ShouldBe(1);
    }

    [TestCase("""{"states":{"update":[{"type":"story","name":"Nope","new_name":"X"}]}}""")]
    [TestCase("""{"states":{"order":[{"type":"story","names":["New","Active"]}]}}""")]
    [TestCase("""{"states":{"add":[{"type":"story","name":"Active","category":"in_progress"}]}}""")]
    [TestCase("""{"states":{"add":[{"type":"story","name":"Odd","category":"sideways"}]}}""")]
    public async Task States_WhenInvalid_ShouldRefuseThePreview(string arguments)
    {
        Error(await CallAsync(Tool, await ProjectAsync(), arguments)).Code.ShouldBeOneOf(ApiErrorCodes.Validation, ApiErrorCodes.NotFound, ApiErrorCodes.Conflict);
    }

    [Test]
    public async Task IssueIntake_WhenApplied_ShouldSaveRunAsAndRounds()
    {
        var project = await ProjectAsync();

        await PreviewAndApplyAsync(project, """{"issue_intake":{"run_as":"me","max_rounds":2}}""");

        var intake = await SettingsAsync(project, "issue_intake");
        intake.GetProperty("run_as").GetString().ShouldNotBeNullOrEmpty();
        intake.GetProperty("max_rounds").GetInt32().ShouldBe(2);
        intake.GetProperty("enabled").GetBoolean().ShouldBeFalse();
    }

    // Turning intake on writes Triage states before its checks finish: the preview has to find the refusal and leave none behind.
    [Test]
    public async Task IssueIntake_WhenTurnedOnWithoutARepository_ShouldRefuseThePreviewAndWriteNothing()
    {
        var project = await ProjectAsync();
        var before = await StoredAsync(project);

        Error(await CallAsync(Tool, project, """{"issue_intake":{"enabled":true,"run_as":"me"}}"""));

        (await StoredAsync(project)).ShouldBe(before);
    }

    [Test]
    public async Task Demos_WhenApplied_ShouldSaveTheEnvironment()
    {
        var project = await ProjectAsync();

        await PreviewAndApplyAsync(project, """{"demos":{"environment":"docker compose up"}}""");

        (await SettingsAsync(project, "demos")).GetProperty("environment").GetString().ShouldBe("docker compose up");
    }

    [Test]
    public async Task Demos_WhenEnvironmentTooLong_ShouldRefuseThePreview()
    {
        Error(await CallAsync(Tool, await ProjectAsync(), $$$"""{"demos":{"environment":"{{{new string('x', 4001)}}}"}}""")).Field.ShouldBe("environment");
    }

    private async Task SetDemosAsync(ArrangedProject project, bool automatic, bool sprintsEnabled)
    {
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync(
            """
            UPDATE project SET sprints_enabled = @sprintsEnabled WHERE id = @id;
            INSERT INTO project_demo_settings (project_id, automatic) VALUES (@id, @automatic)
            ON CONFLICT (project_id) DO UPDATE SET automatic = @automatic
            """,
            new { id = project.Id, automatic, sprintsEnabled });
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Demos_WhenSprintsOffAndAutomaticChanges_ShouldRefuseThePreviewAndWriteNothing(bool stored)
    {
        var project = await ProjectAsync();
        var arguments = $$$"""{"demos":{"automatic":{{{(stored ? "false" : "true")}}},"environment":"docker compose up"}}""";
        await SetDemosAsync(project, stored, sprintsEnabled: false);
        var before = await StoredAsync(project);

        var preview = Error(await CallAsync(Tool, project, arguments));

        preview.ShouldBe((ApiErrorCodes.SprintsDisabled, (string?)null, SprintsOffAutomatic));
        (await StoredAsync(project)).ShouldBe(before);
    }

    [Test]
    public async Task Demos_WhenSprintsAreTurnedOffAfterThePreview_ShouldRefuseTheApply()
    {
        var project = await ProjectAsync();
        const string arguments = """{"demos":{"automatic":false}}""";
        await SetDemosAsync(project, automatic: true, sprintsEnabled: true);
        var plan = await PlanAsync(Tool, project, arguments);
        await SetDemosAsync(project, automatic: true, sprintsEnabled: false);
        var before = await StoredAsync(project);

        Error(await CallAsync(Tool, project, arguments, plan: plan)).ShouldBe((ApiErrorCodes.SprintsDisabled, (string?)null, SprintsOffAutomatic));
        (await StoredAsync(project)).ShouldBe(before);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Demos_WhenSprintsOffAndAutomaticAsStored_ShouldSaveTheEnvironment(bool stored)
    {
        var project = await ProjectAsync();
        await SetDemosAsync(project, stored, sprintsEnabled: false);

        var applied = await PreviewAndApplyAsync(
            project, $$$"""{"demos":{"automatic":{{{(stored ? "true" : "false")}}},"environment":"docker compose up"}}""");

        Fields(applied).ShouldBe(["environment"]);
        var demos = await SettingsAsync(project, "demos");
        demos.GetProperty("automatic").GetBoolean().ShouldBe(stored);
        demos.GetProperty("environment").GetString().ShouldBe("docker compose up");
    }

    [Test]
    public async Task DemoBrand_WhenTokensRefused_ShouldRefuseThePreview()
    {
        Error(await CallAsync(Tool, await ProjectAsync(), """{"brand":{"tokens":"body { color: red }"}}""")).Field.ShouldBe("tokens");
    }

    [Test]
    public async Task DemoBrand_WhenApplied_ShouldSaveTheTokens()
    {
        var project = await ProjectAsync();

        await PreviewAndApplyAsync(project, """{"brand":{"tokens":"--brand: #123456;"}}""");

        (await SettingsAsync(project, "demos")).GetProperty("brand_tokens").GetString().ShouldNotBeNull().ShouldContain("--brand: #123456;");
    }

    [Test]
    public async Task Update_WhenNoSectionOrTwo_ShouldRefuse()
    {
        var project = await ProjectAsync();

        Error(await CallAsync(Tool, project, "{}")).Message.ShouldContain("one section per call");
        Error(await CallAsync(Tool, project, """{"demos":{"automatic":false},"sprints":{"velocity_window":4}}""")).Message.ShouldContain("one section per call");
    }

    [Test]
    public async Task Update_WhenNothingWouldChange_ShouldSaySo()
    {
        var project = await ProjectAsync();

        Error(await CallAsync(Tool, project, $$$"""{"general":{"name":"Project {{{project.Key}}}"}}""")).Message.ShouldContain("Nothing would change");
    }

    [Test]
    public async Task Update_WhenArgumentsDifferFromThePreview_ShouldRefuseAndWriteNothing()
    {
        var project = await ProjectAsync();
        var plan = await PlanAsync(Tool, project, """{"general":{"name":"Previewed"}}""");

        Error(await CallAsync(Tool, project, """{"general":{"name":"Something else"}}""", plan: plan)).Field.ShouldBe("plan");

        (await SettingsAsync(project, "general")).GetProperty("name").GetString().ShouldBe($"Project {project.Key}");
    }

    [Test]
    public async Task Update_WhenSettingChangedSinceThePreview_ShouldRefuseAndKeepTheOtherChange()
    {
        var project = await ProjectAsync();
        const string mine = """{"general":{"name":"Mine"}}""";
        var plan = await PlanAsync(Tool, project, mine);
        await PreviewAndApplyAsync(project, """{"general":{"name":"Theirs"}}""");

        Error(await CallAsync(Tool, project, mine, plan: plan)).Code.ShouldBe(ApiErrorCodes.Conflict);

        (await SettingsAsync(project, "general")).GetProperty("name").GetString().ShouldBe("Theirs");
    }

    [Test]
    public async Task Update_WhenPlanIsForAnotherProject_ShouldRefuse()
    {
        const string arguments = """{"demos":{"environment":"docker compose up"}}""";
        var plan = await PlanAsync(Tool, await ProjectAsync(), arguments);

        Error(await CallAsync(Tool, await ProjectAsync(), arguments, plan: plan)).Field.ShouldBe("plan");
    }

    // Mutation: save under the web surface.
    [Test]
    public async Task Update_WhenApplied_ShouldCountTheSettingsPagesEventOnMcp()
    {
        var project = await ProjectAsync();

        await PreviewAndApplyAsync(project, """{"general":{"meetings_enabled":true}}""");

        var saved = await Usage.WaitForAsync(e => e.Name == UsageEventNames.ProjectSettingsChanged && e.ProjectId == project.Id, Wait);
        saved.Surface.ShouldBe(UsageSurface.Mcp);
        saved.Actor.ShouldBe(UsageActor.ForUser(SeedIds.Users.Joel));
        var meetings = await Usage.WaitForAsync(e => e.Name == UsageEventNames.MeetingsSettingChanged && e.ProjectId == project.Id, Wait);
        (meetings.Surface, meetings.Source).ShouldBe((UsageSurface.Mcp, "tool:update_project_settings"));
    }

    [Test]
    public async Task UpdateProjectSettings_WhenSprintsEnabledFalse_ShouldSaveIt()
    {
        var project = await ProjectAsync();

        var applied = await PreviewAndApplyAsync(project, """{"general":{"sprints_enabled":false}}""");

        Fields(applied).ShouldBe(["sprints_enabled"]);
        (await SettingsAsync(project, "general")).GetProperty("sprints_enabled").GetBoolean().ShouldBeFalse();
        var sprints = await Usage.WaitForAsync(e => e.Name == UsageEventNames.SprintsSettingChanged && e.ProjectId == project.Id, Wait);
        (sprints.Surface, sprints.Source).ShouldBe((UsageSurface.Mcp, "tool:update_project_settings"));
    }

    [Test]
    public async Task UpdateProjectSettings_WhenFindingsIsTurnedOn_ShouldSaveItAndTrackTheChange()
    {
        var project = await ProjectAsync();
        var name = (await SettingsAsync(project, "general")).GetProperty("name").GetString();

        var applied = await PreviewAndApplyAsync(project, """{"general":{"findings_enabled":true}}""");

        Fields(applied).ShouldBe(["findings_enabled", "findings_app_name"]);
        Change(applied, "findings_app_name").ShouldBe(("none", name));
        var general = await SettingsAsync(project, "general");
        general.GetProperty("findings_enabled").GetBoolean().ShouldBeTrue();
        general.GetProperty("findings_app_name").GetString().ShouldBe(name);
        var tracked = await Usage.WaitForAsync(e => e.Name == UsageEventNames.FindingsSettingChanged && e.ProjectId == project.Id, Wait);
        (tracked.Surface, tracked.Source).ShouldBe((UsageSurface.Mcp, "tool:update_project_settings"));
        tracked.Properties[UsageProps.Enabled].ShouldBe(true);
        tracked.Properties.Count.ShouldBe(1);
    }

    [Test]
    public async Task UpdateProjectSettings_WhenTheFindingsAppNameIsTaken_ShouldRefuseThePreviewAndWriteNothing()
    {
        var other = await ProjectAsync();
        var project = await ProjectAsync();
        await using (var database = await OpenDatabaseAsync())
        {
            await ProjectFindings.SetEnabledAsync(database, other.Id, $"Taken {other.Key}");
        }

        var before = await StoredAsync(project);

        var preview = Error(await CallAsync(Tool, project, $$$"""{"general":{"findings_enabled":true,"findings_app_name":"taken {{{other.Key}}}"}}"""));

        (preview.Code, preview.Field).ShouldBe((ApiErrorCodes.Validation, "findingsAppName"));
        (await StoredAsync(project)).ShouldBe(before);
    }

    [Test]
    public async Task UpdateProjectSettings_WhenTheProjectNameIsBlankAndFindingsIsTurnedOn_ShouldRefuseTheProjectName()
    {
        var project = await ProjectAsync();
        var before = await StoredAsync(project);

        var preview = Error(await CallAsync(Tool, project, """{"general":{"name":"  ","findings_enabled":true}}"""));

        preview.ShouldBe((ApiErrorCodes.Validation, (string?)null, "A project needs a name."));
        (await StoredAsync(project)).ShouldBe(before);
    }

    [Test]
    public async Task UpdateProjectSettings_WhenASprintHasToBeClosed_ShouldRefuseSprintsOffAndWriteNothing()
    {
        var project = await ProjectAsync();
        const string arguments = """{"general":{"name":"Renamed","sprints_enabled":false}}""";
        var plan = await PlanAsync(Tool, project, arguments);
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync(
                "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (gen_random_uuid(), @Id, 'Sprint 2', current_date - 3, current_date + 3)",
                new { project.Id });
        }

        var before = await StoredAsync(project);

        var preview = Error(await CallAsync(Tool, project, arguments));
        var apply = Error(await CallAsync(Tool, project, arguments, plan: plan));

        var refused = (ApiErrorCodes.Conflict, (string?)"sprintsEnabled", "Sprint 2 is still running. Close it, then turn sprints off.");
        preview.ShouldBe(refused);
        apply.ShouldBe(refused);
        (await StoredAsync(project)).ShouldBe(before);
    }

    [Test]
    public async Task UpdateProjectSettings_WhenDesignEnabledGiven_ShouldSaveIt()
    {
        var project = await ProjectAsync();

        var applied = await PreviewAndApplyAsync(project, """{"general":{"design_enabled":true}}""");

        Fields(applied).ShouldBe(["design_enabled"]);
        (await SettingsAsync(project, "general")).GetProperty("design_enabled").GetBoolean().ShouldBeTrue();
        var design = await Usage.WaitForAsync(e => e.Name == UsageEventNames.DesignSettingChanged && e.ProjectId == project.Id, Wait);
        (design.Surface, design.Source).ShouldBe((UsageSurface.Mcp, "tool:update_project_settings"));
    }

    [Test]
    public async Task UpdateProjectSettings_WhenDesignReviewEnabledGivenWithDesignOn_ShouldSaveIt()
    {
        var project = await ProjectAsync();

        var applied = await PreviewAndApplyAsync(project, """{"general":{"design_enabled":true,"design_review_enabled":true}}""");

        Fields(applied).ShouldBe(["design_enabled", "design_review_enabled"]);
        (await SettingsAsync(project, "general")).GetProperty("design_review_enabled").GetBoolean().ShouldBeTrue();
        var review = await Usage.WaitForAsync(e => e.Name == UsageEventNames.DesignReviewSettingChanged && e.ProjectId == project.Id, Wait);
        (review.Surface, review.Source).ShouldBe((UsageSurface.Mcp, "tool:update_project_settings"));
    }
}
