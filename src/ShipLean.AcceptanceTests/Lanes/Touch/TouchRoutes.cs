using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Design;
using ShipLean.AcceptanceTests.Pages.Meetings;
using ShipLean.TestSupport;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Touch;

// Every SPA route (ScreenIds.All) as the phone route sweep opens it, on the seed. A new route adds one line here, or
// TouchRoutes_ShouldCoverEveryScreen fails. A swept route's ready ids render only once its data has (a seeded row, card
// or the item's key; where the seed has nothing, an element its loaded query renders), one per query the screen waits
// on, never the page wrapper, which shows before the data and would let the sweep pass a skeleton. The exempt routes
// are not swept and keep their page wrappers.
public static class TouchRoutes
{
    private const string Project = "SHIP";

    public static readonly IReadOnlyDictionary<string, TouchRoute> All = new Dictionary<string, TouchRoute>(StringComparer.Ordinal)
    {
        ["login"] = new(_ => "/login", [AuthTestIds.SignInForm], SignedOut: true),
        ["newProject"] = new(_ => Links.NewProject(), [PagesTestIds.NewProjectPage]),
        ["instanceSettings"] = new(_ => Links.InstanceSettings("general"), [PagesTestIds.InstanceSettingsPage]),
        ["profile"] = new(_ => Links.Profile(), [SettingsTestIds.MyProjectRow]),
        ["importStart"] = new(_ => Links.JiraImportStart(), [PagesTestIds.ImportPage]),
        ["storiesBacklog"] = new(_ => Links.Backlog(Project, "stories"), [BacklogTestIds.Row]),
        ["featuresBacklog"] = new(_ => Links.Backlog(Project, "features"), [BacklogTestIds.Row]),
        ["epicsBacklog"] = new(_ => Links.Backlog(Project, "epics"), [BacklogTestIds.Row]),
        ["workItem"] = new(_ => Links.WorkItem(Project, "SHIP-141"), [WorkItemTestIds.Key]),
        ["workItemAttachment"] = new(
            attachment => $"{Links.WorkItem(Project, "SHIP-101")}/attachments/{attachment}", [ComponentTestIds.Markdown]),
        ["agentRun"] = new(_ => $"{Links.WorkItem(Project, "SHIP-141")}/runs/touch-sweep-run", [InspectionTestIds.RunPageNarrow]),
        ["taskChanges"] = new(_ => Links.TaskChanges(Project, "SHIP-172"), [TaskChangesTestIds.NarrowNotice]),
        ["featureBoard"] = new(_ => Links.FeatureBoard(Project, "SHIP-101"), [TaskboardTestIds.Card]),
        ["featureTimeline"] = new(_ => $"{Links.WorkItem(Project, "SHIP-101")}/timeline", [PagesTestIds.FeatureTimelinePage]),
        // The seeded SHIP-101 has no video, so its Demo page is the header and the band under it, both from the demo's read.
        ["featureDemo"] = new(_ => $"{Links.WorkItem(Project, "SHIP-101")}/demo", [FeatureDemoTestIds.FeatureDemoPanel]),
        ["taskBoards"] = new(_ => Links.TaskBoards(Project), [TaskBoardsTestIds.Row, TaskBoardsTestIds.NoFeature]),
        ["noFeatureBoard"] = new(_ => $"{Links.TaskBoards(Project)}/none", [TaskboardTestIds.Card]),
        ["storiesBoard"] = new(_ => Links.Board(Project, "stories"), [BoardTestIds.Card]),
        ["featuresBoard"] = new(_ => Links.Board(Project, "features"), [BoardTestIds.Card]),
        ["epicsBoard"] = new(_ => Links.Board(Project, "epics"), [BoardTestIds.Card]),
        ["sprints"] = new(_ => Links.Sprints(Project), [SprintsTestIds.ListRow, SprintsTestIds.NewSprintOpen]),
        ["sprintBacklog"] = new(
            _ => Links.SprintBacklog(Project, SeedIds.Sprints.Sprint24), [SprintsTestIds.StoryRow, SprintsTestIds.KpiCapacityEdit]),
        ["taskboard"] = new(_ => Links.Taskboard(Project, SeedIds.Sprints.Sprint24), [TaskboardTestIds.Card]),
        ["capacity"] = new(_ => Links.SprintCapacity(Project, SeedIds.Sprints.Sprint24), [SprintsTestIds.CapacityRow]),
        ["sprintRetro"] = new(_ => Links.SprintRetro(Project, SeedIds.Sprints.Sprint23), [RetrosTestIds.RetroNumbers]),
        ["sprintDemo"] = new(_ => Links.SprintDemo(Project, SeedIds.Sprints.Sprint24), [DemosTestIds.DemoStatusMessage]),
        ["retros"] = new(_ => Links.Retros(Project), [RetrosTestIds.RetrosSearchPanel]),
        ["retroFeatures"] = new(_ => Links.RetroFeatures(Project), [RetrosTestIds.RetroFeaturesPanel]),
        ["retroItem"] = new(_ => Links.RetroItem(Project, "SHIP-101"), [RetrosTestIds.RetroItemChildRow]),
        ["retroInsights"] = new(_ => Links.RetroInsights(Project), [RetrosTestIds.RetroThemeCards]),
        ["inspectionMetrics"] = new(_ => $"/p/{Project}/inspection", [InspectionMetricsTestIds.Page]),
        ["jiraImport"] = new(_ => Links.JiraImport(Project), [PagesTestIds.ImportPage]),
        ["projectSettings"] = new(_ => Links.ProjectSettings(Project, "general"), [SettingsTestIds.GeneralName]),
        ["authorize"] = new(_ => "/authorize", [AgentsTestIds.AuthorizePage]),
        // A valid RFC 7636 challenge, so the confirm card renders (not the missing-link state).
        ["mobileSignIn"] = new(
            _ => "/mobile/sign-in?challenge=E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM&state=touch-sweep&device=Sweep%20phone",
            [MobileSignInTestIds.SignIn]),
        ["projectSettingsIndex"] = new(_ => $"/p/{Project}/settings", [SettingsTestIds.SettingsIndexRow]),
        // Findings is off in the seed: the sweep's own arrange turns it on and sends the rows (TouchRouteSweepTests).
        ["findings"] = new(_ => $"/p/{Project}/findings", [FindingsTestIds.NameRow]),
        ["waysOfWorking"] = new(_ => Links.WaysOfWorking(Project, "brief"), [PromptsTestIds.DetailName]),
        // The shell's page wrappers until the Meetings pages fill their slots (SHIP-2339), which then name a ready id each.
        ["meetings"] = new(_ => MeetingsShell.ListPath(Project), [MeetingsTestIds.MeetingsPage]),
        ["meeting"] = new(_ => MeetingsShell.MeetingPath(Project, "SHIP-88"), [MeetingsTestIds.MeetingPage]),
        // Each Rituals route names an id its loaded screen renders: the list's row, the form's name field (new, and the seeded
        // ritual's edit form), the ritual page's body and its first run row (the runs are read apart from the ritual).
        ["rituals"] = new(_ => $"/p/{Project}/rituals", [RitualsTestIds.Row]),
        ["ritualNew"] = new(_ => $"/p/{Project}/rituals/new", [RitualsTestIds.FormName]),
        ["ritual"] = new(_ => $"/p/{Project}/rituals/{SeedIds.Rituals.RitualNightly}", [RitualsTestIds.PageBody, RitualsTestIds.RunRow]),
        ["ritualEdit"] = new(_ => $"/p/{Project}/rituals/{SeedIds.Rituals.RitualNightly}/edit", [RitualsTestIds.FormName]),
        // Design is on for SHIP and SHIP-104 has marked files (SeedIds.Design); the rows need the Design endpoints.
        // The seeded project has a repository and the Test host reads none, so both pages render the card that says it is not read yet.
        ["designOverview"] = new(_ => DesignShell.OverviewPath(Project), [DesignTestIds.StateCard]),
        ["designTokens"] = new(_ => DesignShell.TokensPath(Project), [DesignTestIds.StateCard]),
        ["designMockups"] = new(_ => DesignShell.MockupsPath(Project), [DesignTestIds.ListRow]),
        // The seeded design's review page (SHIP-104's review.html), not the plain viewer: with no ?file the viewer opens the
        // oldest page, dashboard.html (see Extra).
        ["designMockup"] = new(_ => DesignShell.MockupPath(Project, "SHIP-104") + "?file=review.html", [DesignReviewTestIds.MobileBar]),
    };

    // Rows swept on top of All, outside the ScreenIds.All keys check: the same screen reached another way.
    public static readonly IReadOnlyDictionary<string, TouchRoute> Extra = new Dictionary<string, TouchRoute>(StringComparer.Ordinal)
    {
        ["designMockupViewer"] = new(_ => DesignShell.MockupPath(Project, "SHIP-104") + "?file=dashboard.html", [DesignTestIds.MockupHeader]),
    };

    // Opens a route and checks it against the touch rules: a route in TouchPendingRoutes must still break them (so a
    // finished route can't stay listed), any other route must follow them.
    public static async Task CheckAsync(IPage page, string screenId, Guid markdownAttachment)
    {
        var route = All.TryGetValue(screenId, out var known) ? known : Extra[screenId];
        await page.GotoAsync(route.Url(markdownAttachment));
        foreach (var readyTestId in route.ReadyTestIds)
        {
            await Assertions.Expect(page.GetByTestId(readyTestId).First).ToBeVisibleAsync();
        }

        var violations = await TouchRules.ViolationsAsync(page);

        if (TouchPendingRoutes.All.ContainsKey(screenId))
        {
            violations.ShouldNotBeEmpty($"{screenId} passes on a phone: delete its line from TouchPendingRoutes");
        }
        else
        {
            violations.ShouldBeEmpty($"{screenId} breaks the touch rules on a phone:\n{string.Join("\n", violations)}");
        }
    }
}
