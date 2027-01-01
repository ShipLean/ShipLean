using System.Text.RegularExpressions;
using Npgsql;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Board;
using ShipLean.AcceptanceTests.Pages.FeatureBoard;
using ShipLean.AcceptanceTests.Pages.InspectionMetrics;
using ShipLean.AcceptanceTests.Pages.Settings;
using ShipLean.AcceptanceTests.Pages.Shell;
using ShipLean.AcceptanceTests.Pages.Sprints;
using ShipLean.AcceptanceTests.Pages.Taskboard;
using ShipLean.Contracts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Journeys.Sprintless;

// Storefront while its Sprint 24 is running. Joel (its admin) turns sprints off, Priya (a member) works without them,
// and Joel turns them back on. The tests are one story and run in order on one database.
[TestFixture]
public class SprintlessJourneyTests : SeededAcceptanceTest
{
    private const string Project = "SHIP";

    // Text a person wrote that has the word in it: an item, a meeting's summary and a retro point.
    private static readonly string[] WrittenByPeople =
    [
        "Export sprint report to CSV",
        "Checkout v2 goes into the sprint once Contoso sends the sandbox keys; mobile sign-in waits for the next sprint.",
        "Agree the sign-in decision before the sprint starts, so Mobile sign-in is not blocked mid-sprint.",
    ];

    // What a work item's page draws last when it has no comments and no files: each comes from a read of its own.
    private static readonly string[] EmptyItem =
        [WorkItemTestIds.Key, WorkItemTestIds.CommentsEmpty, WorkItemTestIds.AttachmentsEmpty];

    // The screens checked for sprint wording. Ready lists ids that show only once the screen's reads are in, one for
    // each read that brings words. Marker is something of the screen's own that the words read from it must hold.
    // SaysSprintWhenOn marks the screens whose content names sprints while they are on. Records are the lines that keep
    // a past sprint's name on purpose.
    private static readonly Screen[] Screens =
    [
        new(Links.Backlog(Project, "stories"), [BacklogTestIds.Row], "Pay with saved card", true),
        new(Links.Backlog(Project, "features"), [BacklogTestIds.Row], "Checkout v2", true),
        new(Links.Backlog(Project, "epics"), [BacklogTestIds.Row], "Checkout conversion", true),
        new(Links.WorkItem(Project, "SHIP-141"), EmptyItem, "SHIP-141", true),
        new(Links.WorkItem(Project, "SHIP-172"), [.. EmptyItem, TaskChangesTestIds.SectionEmpty], "SHIP-172", true),
        new(
            Links.WorkItem(Project, "SHIP-101"),
            [
                WorkItemTestIds.Key, FeatureTestIds.LinkCard, FeatureTestIds.LinkMeeting, FeatureTestIds.RailItem,
                FeatureTestIds.LogEmpty, TimelineTestIds.KeyDates,
            ],
            "SHIP-101",
            false)
        {
            // The Demo section is there only without sprints.
            ReadyWhenOff = [FeatureDemoTestIds.FeatureDemoSectionNote],
            // The meeting linked to this Feature. The same words anywhere else would be the app's own.
            AlsoWritten = ["Sprint planning"],
        },
        new(Links.WorkItem(Project, "SHIP-89"), EmptyItem, "SHIP-89", true),
        new(Links.Board(Project, "stories"), [BoardTestIds.Card], "Pay with saved card", true) { Opens = BoardTestIds.FilterToggle },
        new(Links.Board(Project, "features"), [BoardTestIds.Card], "Checkout v2", false),
        new(Links.Board(Project, "epics"), [BoardTestIds.Card], "Checkout conversion", false),
        new(Links.TaskBoards(Project), [TaskBoardsTestIds.Row], "Checkout v2", false),
        new(Links.FeatureBoard(Project, "SHIP-101"), [TaskboardTestIds.Card], "SHIP-172", true),
        new($"{Links.TaskBoards(Project)}/none", [TaskboardTestIds.Card], "SHIP-182", false),
        new(Links.Retros(Project), [RetrosTestIds.RetrosSearchPanel], "Mobile sign-in", true, "Sprint", "Sprint 24"),
        new(Links.RetroFeatures(Project), [RetrosTestIds.RetroFeaturesPanel], "Features with retros", false),
        new(Links.RetroItem(Project, "SHIP-101"), [RetrosTestIds.RetroItemChildRow], "SHIP-101", true),
        new(Links.RetroInsights(Project), [RetrosTestIds.RetroRecurringTable], "Recurring themes", true),
        new(InspectionMetricsPage.Path(Project), [InspectionMetricsTestIds.Overview], "Inspection", true),
        new(InspectionMetricsPage.Path(Project, "leadtime"), [InspectionMetricsTestIds.LeadTime, InspectionMetricsTestIds.PeriodRow], "Inspection", true),
        new(InspectionMetricsPage.Path(Project, "quality"), [InspectionMetricsTestIds.Quality], "Inspection", true),
        // No task of the seed has agent runs, so Cost has little to read: InspectionWeeks.spec.tsx reads it with numbers in it.
        new(InspectionMetricsPage.Path(Project, "cost"), [InspectionMetricsTestIds.Cost], "Inspection", false),
    ];

    private TestUser _user = TestUser.Joel;
    private SprintData? _whenTurnedOff;

    protected override TestUser SignedInAs => _user;

    [Test]
    [Order(1)]
    public async Task Sprintless_WhenSprintsAreOn_ShouldNameSprintsOnTheScreensChecked()
    {
        var unheard = new List<string>();

        foreach (var screen in Screens)
        {
            var words = await ReadAsync(screen, sprintsOn: true);
            words.Content.ShouldContain(line => line.Contains(screen.Marker), screen.Path);
            if (screen.SaysSprintWhenOn && SprintWording(words.Content, screen).Count == 0)
            {
                unheard.Add(screen.Path);
            }
            SprintWording(words.Window, screen).ShouldNotBeEmpty(screen.Path);
        }

        unheard.ShouldBeEmpty("the check for sprint wording reads nothing on these screens, so it can't say they are clean");
        await Page.GotoAsync(Links.Board(Project, "stories"));
        await Page.GetByTestId(BoardTestIds.FilterToggle).ClickAsync();
        await Expect(Page.GetByTestId(BoardTestIds.FilterSprint)).ToBeVisibleAsync();
    }

    [Test]
    [Order(2)]
    public async Task Sprintless_WhenTurnedOff_ShouldMoveWorkOnTaskBoards()
    {
        await TurnSprintsOffAsync();
        await SwitchToAsync(TestUser.Priya);
        var moves = new TaskboardMoves(Page);
        var board = new FeatureBoardPage(Page);

        await Page.GotoAsync(Links.Backlog(Project));
        await Page.GetByTestId(ShellTestIds.NavTaskBoards).ClickAsync();
        await Expect(Page.GetByTestId(ShellTestIds.NavSprints)).ToHaveCountAsync(0);
        await Page.GetByTestId(TaskBoardsTestIds.RowTitle).Filter(new() { HasTextString = "Checkout v2" }).ClickAsync();
        await Expect(board.Header).ToContainTextAsync("Checkout v2");

        var row = board.Board.RowTitled("Address autocomplete");
        var moved = await moves.DragToCellAsync(moves.Card("SHIP-176"), TaskboardMoves.Cell(row, TaskboardMoves.ActiveColumn));
        moved.Ok.ShouldBeTrue(await moved.TextAsync());
        await Page.ReloadAsync();
        await Expect(TaskboardMoves.Cell(row, TaskboardMoves.ActiveColumn).GetByTestId(TaskboardTestIds.CardKey))
            .ToHaveTextAsync("SHIP-176");

        await Page.GetByTestId(ShellTestIds.NavTaskBoards).ClickAsync();
        await Page.GetByTestId(TaskBoardsTestIds.NoFeatureOpen).ClickAsync();
        var loose = board.Board.RowTitled("Loose tasks");
        var active = TaskboardMoves.Cell(loose, TaskboardMoves.ActiveColumn).GetByTestId(TaskboardTestIds.CardKey);
        await Expect(active).ToHaveTextAsync(["SHIP-183"]);

        var movedLoose = await moves.DragToCellAsync(moves.Card("SHIP-182"), TaskboardMoves.Cell(loose, TaskboardMoves.ActiveColumn));
        movedLoose.Ok.ShouldBeTrue(await movedLoose.TextAsync());
        await Page.ReloadAsync();
        await Expect(active).ToHaveCountAsync(2);
        await Expect(active.Filter(new() { HasTextString = "SHIP-182" })).ToHaveCountAsync(1);
    }

    [Test]
    [Order(3)]
    public async Task Sprintless_WhenTurnedOff_ShouldMoveStoriesAndActionItemsOnTheStoriesBoard()
    {
        const string story = "Address autocomplete";
        const string action = "Common brief: screenshot baselines come from the CI report";
        var board = new BoardScreen(Page);
        var moves = new BoardMoves(Page);
        await board.OpenAsync(Project, "stories");
        await Page.GetByTestId(BoardTestIds.FilterToggle).ClickAsync();
        await Expect(Page.GetByTestId(BoardTestIds.FilterKeyword)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(BoardTestIds.FilterSprint)).ToHaveCountAsync(0);

        var movedStory = await moves.DragToCellAsync(board.CardTitled(story), moves.Cell("Default lane", BoardMoves.InReviewColumn));
        movedStory.Ok.ShouldBeTrue(await movedStory.TextAsync());
        await Page.ReloadAsync();
        await Expect(board.CellOfTitled(story)).ToHaveAttributeAsync("data-column", "col-in-review");

        var movedAction = await moves.DragToCellAsync(board.CardTitled(action), moves.Cell("Default lane", BoardMoves.InProgressColumn));
        movedAction.Ok.ShouldBeTrue(await movedAction.TextAsync());
        await Page.ReloadAsync();
        await Expect(board.CellOfTitled(action)).ToHaveAttributeAsync("data-column", "col-in-progress");
    }

    [Test]
    [Order(4)]
    public async Task Sprintless_WhenTurnedOff_ShouldCountTheSameOnTheNoFeatureRowAndBoard()
    {
        // One open story with no Feature, so that the closed count and the total differ.
        var created = await Page.APIRequest.PostAsync("/api/work-items", new()
        {
            DataObject = new { projectId = SeedIds.Projects.Ship, type = "story", title = "Gift receipt for guests" },
            Headers = new Dictionary<string, string> { [ClientHeader.Name] = "acceptance-test" },
        });
        created.Ok.ShouldBeTrue(await created.TextAsync());

        await Page.GotoAsync(Links.TaskBoards(Project));
        var row = Page.GetByTestId(TaskBoardsTestIds.NoFeature);
        await Expect(row.GetByTestId(TaskBoardsTestIds.Stories)).ToHaveTextAsync("28 of 29 closed · 2 loose tasks");
        await Expect(row.GetByTestId(TaskBoardsTestIds.Estimate)).ToHaveTextAsync("82 of 82");

        await row.GetByTestId(TaskBoardsTestIds.NoFeatureOpen).ClickAsync();
        await Expect(Page.GetByTestId(NoFeatureBoardTestIds.Stories)).ToHaveTextAsync("28 of 29 stories and bugs closed");
        await Expect(Page.GetByTestId(NoFeatureBoardTestIds.Points)).ToHaveTextAsync("82/82 pts");
        await Expect(Page.GetByTestId(NoFeatureBoardTestIds.LooseTasks)).ToHaveTextAsync("2 loose tasks");
        // The rows and cards the numbers are of: one open story, 28 closed ones folded away, and two loose tasks.
        var rows = new SprintTaskboard(Page);
        await Expect(rows.RowTitled("Gift receipt for guests")).ToHaveCountAsync(1);
        await Expect(Page.GetByTestId(NoFeatureBoardTestIds.ClosedFold)).ToHaveTextAsync("Show 28 closed stories and bugs");
        await Expect(rows.RowTitled("Loose tasks").GetByTestId(TaskboardTestIds.Card)).ToHaveCountAsync(2);
    }

    [Test]
    [Order(5)]
    public async Task Sprintless_WhenTurnedOff_ShouldShowNoSprintWording()
    {
        var worded = new List<string>();

        foreach (var screen in Screens)
        {
            var words = await ReadAsync(screen, sprintsOn: false);
            words.Content.ShouldContain(line => line.Contains(screen.Marker), screen.Path);
            worded.AddRange(SprintWording(words.Window, screen).Select(line => $"{screen.Path}: {line}"));
        }

        worded.ShouldBeEmpty(string.Join("\n", worded));
    }

    [Test]
    [Order(6)]
    public async Task Sprintless_WhenTurnedBackOn_ShouldRestoreSprints()
    {
        var before = _whenTurnedOff.ShouldNotBeNull("the sprints are recorded as they are turned off, by the test before");
        await SwitchToAsync(TestUser.Joel);
        var settings = new SettingsDraftPage(Page);
        await settings.OpenAsync();

        await Page.GetByTestId(SettingsTestIds.SprintsEnabled).CheckAsync();
        var saved = await settings.SaveAsync();
        saved.Ok.ShouldBeTrue(await saved.TextAsync());

        var after = await ReadSprintDataAsync();
        after.Sprints.ShouldBe(before.Sprints);
        after.Assignments.ShouldBe(before.Assignments);
        await Expect(Page.GetByTestId(ShellTestIds.NavTaskBoards)).ToHaveCountAsync(0);
        await Page.GetByTestId(ShellTestIds.NavSprints).ClickAsync();
        await Expect(Page.GetByTestId(SprintsTestIds.ListRow)).ToHaveCountAsync(before.Sprints.Count);
        // A task that was moved while sprints were off is still in its sprint.
        var sprint = before.Assignments["SHIP-176"];
        await Page.GotoAsync(Links.WorkItem(Project, "SHIP-176"));
        await Expect(Page.GetByTestId(WorkItemTestIds.Sprint)).ToHaveValueAsync(sprint.ToString());
    }

    // The settings page stops at the running sprint; closing it moves its unfinished work on, and then the save goes.
    private async Task TurnSprintsOffAsync()
    {
        var settings = new SettingsDraftPage(Page);
        var closing = new SprintEndPrompt(Page);
        var stop = Page.GetByTestId(SettingsTestIds.SprintStop);
        await settings.OpenAsync();
        await Page.GetByTestId(SettingsTestIds.SprintsEnabled).UncheckAsync();
        await Expect(stop).ToContainTextAsync("Sprint 24 is still running");
        await Page.GetByTestId(SettingsTestIds.SprintStopClose).ClickAsync();
        var closed = await closing.ApplyAsync(SeedIds.Sprints.Sprint24);
        closed.Ok.ShouldBeTrue(await closed.TextAsync());
        await Expect(stop).ToHaveCountAsync(0);
        _whenTurnedOff = await ReadSprintDataAsync();
        var saved = await settings.SaveAsync();
        saved.Ok.ShouldBeTrue(await saved.TextAsync());
        await Expect(settings.TabSprints).ToHaveCountAsync(0);
    }

    private async Task SwitchToAsync(TestUser user)
    {
        _user = user;
        await SignInAsync();
    }

    private async Task<Words> ReadAsync(Screen screen, bool sprintsOn)
    {
        await Page.GotoAsync(screen.Path);
        // The side menu draws the project's own entries once the project list is in.
        await Expect(Page.GetByTestId(ShellTestIds.ProjectButton)).ToContainTextAsync("Storefront");
        foreach (var testId in sprintsOn ? screen.Ready : screen.Ready.Concat(screen.ReadyWhenOff))
        {
            await Expect(Page.GetByTestId(testId).First).ToBeVisibleAsync();
        }
        await Expect(Page.GetByTestId(AppTestIds.ShellMain)).Not.ToContainTextAsync("Loading");
        if (screen.Opens is { } opens)
        {
            await Page.GetByTestId(opens).ClickAsync();
            await Expect(Page.GetByTestId(BoardTestIds.FilterKeyword)).ToBeVisibleAsync();
        }

        return new Words(await PageWords.OfContentAsync(Page), await PageWords.OfWindowAsync(Page));
    }

    // The lines that say "sprint" and are the app's own words: what people wrote and the kept records are taken out.
    private static List<string> SprintWording(IEnumerable<string> lines, Screen screen) =>
        lines
            .Where(line => !screen.Records.Contains(line))
            .Select(line => WrittenByPeople.Concat(screen.AlsoWritten).Aggregate(line, (rest, written) => rest.Replace(written, "")))
            .Where(line => Regex.IsMatch(line, "sprint", RegexOptions.IgnoreCase))
            .Distinct()
            .ToList();

    // Every sprint of the project as it is saved, and which sprint each of its work items is in.
    private async Task<SprintData> ReadSprintDataAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        var sprints = new List<string>();
        await using (var command = new NpgsqlCommand(
            "SELECT concat_ws('|', id, name, start_date, end_date, goal, rollover_status, archived_at) FROM sprint "
            + "WHERE project_id = @projectId ORDER BY id",
            connection))
        {
            command.Parameters.AddWithValue("projectId", SeedIds.Projects.Ship);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                sprints.Add(reader.GetString(0));
            }
        }
        var assignments = new SortedDictionary<string, Guid>(StringComparer.Ordinal);
        await using (var command = new NpgsqlCommand(
            "SELECT key, sprint_id FROM work_item WHERE project_id = @projectId AND sprint_id IS NOT NULL", connection))
        {
            command.Parameters.AddWithValue("projectId", SeedIds.Projects.Ship);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                assignments.Add(reader.GetString(0), reader.GetGuid(1));
            }
        }
        return new SprintData(sprints, assignments);
    }

    private sealed record Screen(string Path, IReadOnlyList<string> Ready, string Marker, bool SaysSprintWhenOn, params string[] Records)
    {
        // Ids waited for only while sprints are off.
        public IReadOnlyList<string> ReadyWhenOff { get; init; } = [];

        // Text a person wrote with the word in it that only this screen shows.
        public IReadOnlyList<string> AlsoWritten { get; init; } = [];

        // The test id of a filter button to press first, so its controls are read too.
        public string? Opens { get; init; }
    }

    private sealed record Words(string[] Content, string[] Window);

    private sealed record SprintData(IReadOnlyList<string> Sprints, IReadOnlyDictionary<string, Guid> Assignments);
}
