using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Inspection;
using ShipLean.Contracts.Views.InspectionMetrics;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.InspectionMetrics;

namespace ShipLean.WebApi.Tests.InspectionMetrics;

// One history in the empty project, read by a user in Auckland (UTC+13) on Wednesday 18 Nov 2026 at 13:00 there. Agent runs are on,
// with faked token totals. TResolved (no commit, resolved 30 Sep) is the first measured work. TSunday's last commit is Sunday
// 1 Nov 23:30 in Auckland; TMonday's is Monday 2 Nov 00:30 there, which is still Sunday in UTC, and it has an older commit of
// 15 Sep. A removed task ended in August, and a task resolved on 8 Sep and started again since has no end. A bug was filed on 6 Oct.
public abstract class InspectionMetricsWeeksScenario : ApiFixture
{
    protected static readonly Guid Empt = SeedIds.Projects.Empt;

    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private FakeTimeProvider? _clock;
    private readonly FakeTaskTokenTotals _tokens = new();
    private int _sha;

    protected string Resolved { get; private set; } = string.Empty;

    protected string Sunday { get; private set; } = string.Empty;

    protected string Monday { get; private set; } = string.Empty;

    protected Guid SprintId { get; } = Guid.NewGuid();

    protected abstract bool SprintsEnabled { get; }

    // The reader's time zone and the instant they read at.
    protected virtual string ViewerTimeZone => "Pacific/Auckland";

    protected virtual DateTimeOffset Now => Utc(11, 18, 0, 0);

    private FakeTimeProvider Clock => _clock ??= new FakeTimeProvider(Now);

    protected override IReadOnlyDictionary<string, string?> HostSettings => new Dictionary<string, string?>
    {
        ["SHIPLEAN_INSPECTION"] = "on",
        ["SHIPLEAN_INSPECTION_STORE"] = "tempo-loki",
        ["SHIPLEAN_INSPECTION_TEMPO_URL"] = "http://127.0.0.1:9/tempo",
        ["SHIPLEAN_INSPECTION_LOKI_URL"] = "http://127.0.0.1:9/loki",
    };

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.AddSingleton<TimeProvider>(Clock);
        services.RemoveAll<ITaskTokenTotals>();
        services.AddSingleton<ITaskTokenTotals>(_tokens);
    };

    [OneTimeSetUp]
    public async Task ArrangeHistory()
    {
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync("UPDATE app_user SET time_zone = @ViewerTimeZone WHERE id = @id", new { ViewerTimeZone, id = SeedIds.Users.Joel });
            await connection.ExecuteAsync("UPDATE project SET sprints_enabled = @SprintsEnabled WHERE id = @Empt", new { SprintsEnabled, Empt });
            await connection.ExecuteAsync(
                "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@SprintId, @Empt, 'Sprint 1', '2026-10-26', '2026-11-06')",
                new { SprintId, Empt });
        }
        using var put = await Api.PutJsonAsync("api/inspection/projects/EMPT/settings", new InspectionProjectSettingsDto(true, false, null, null, "tempoLoki"));
        put.StatusCode.ShouldBe(HttpStatusCode.OK);
        await ArrangeTasksAsync();
    }

    protected virtual async Task ArrangeTasksAsync()
    {
        var active = SeedIds.States.Empt.TaskActive;
        var resolved = SeedIds.States.Empt.TaskResolved;

        var t1 = await ItemAsync("task", Utc(9, 29, 0, 0));
        await MoveAsync(t1.Id, 2, Utc(9, 29, 1, 0), active);
        await MoveAsync(t1.Id, 3, Utc(9, 30, 0, 0), resolved);

        var sunday = await ItemAsync("task", Utc(10, 31, 0, 0));
        await MoveAsync(sunday.Id, 2, Utc(10, 31, 1, 0), active);
        await CommitAsync(sunday.Id, Utc(11, 1, 10, 30));

        var monday = await ItemAsync("task", Utc(9, 14, 0, 0));
        await MoveAsync(monday.Id, 2, Utc(9, 14, 1, 0), active);
        await CommitAsync(monday.Id, Utc(9, 15, 0, 0));
        await CommitAsync(monday.Id, Utc(11, 1, 11, 30));

        var removed = await ItemAsync("task", Utc(8, 3, 0, 0));
        await MoveAsync(removed.Id, 2, Utc(8, 3, 1, 0), active);
        await CommitAsync(removed.Id, Utc(8, 4, 0, 0));
        await MoveAsync(removed.Id, 3, Utc(8, 5, 0, 0), SeedIds.States.Empt.TaskRemoved);

        var reopened = await ItemAsync("task", Utc(9, 7, 0, 0));
        await MoveAsync(reopened.Id, 2, Utc(9, 8, 0, 0), resolved);
        await MoveAsync(reopened.Id, 3, Utc(10, 29, 0, 0), active);

        await ItemAsync("bug", Utc(10, 6, 0, 0));

        (Resolved, Sunday, Monday) = (t1.Key, sunday.Key, monday.Key);
        _tokens.Totals = new TaskTokenTotals(true, null, null, new Dictionary<string, TaskTokens>(StringComparer.Ordinal)
        {
            [sunday.Key] = new TaskTokens(1, 600, 400, ["model"]),
        });
    }

    protected static DateTimeOffset Utc(int month, int day, int hour, int minute) => new(2026, month, day, hour, minute, 0, TimeSpan.Zero);

    protected async Task<string> ReadAsync(string query)
    {
        using var response = await Api.GetAsync($"api/projects/{Empt}/inspection-metrics{query}");
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return text;
    }

    protected async Task<InspectionMetricsViewDto> GetAsync(string query) => JsonSerializer.Deserialize<InspectionMetricsViewDto>(await ReadAsync(query), Wire)!;

    protected async Task<(Guid Id, string Key)> ItemAsync(string type, DateTimeOffset at)
    {
        await using var connection = await OpenDatabaseAsync();
        var id = await new WorkItemBuilder(Empt).WithType(type).WithCreatedAt(at).WithCreatedBy(SeedIds.Users.Joel).InsertAsync(connection);
        await connection.ExecuteAsync("UPDATE revision SET changed_at = @at WHERE work_item_id = @id AND rev = 1", new { id, at });
        return (id, await connection.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id }) ?? throw new InvalidOperationException());
    }

    protected async Task MoveAsync(Guid id, int rev, DateTimeOffset at, Guid state)
    {
        await using var connection = await OpenDatabaseAsync();
        await new RevisionBuilder(id).WithRev(rev).WithChangedAt(at).WithChangedBy(SeedIds.Users.Joel)
            .WithChanges($$"""[{"field":"state","from":null,"to":"{{state}}"}]""").InsertAsync(connection);
        await connection.ExecuteAsync("UPDATE work_item SET state_id = @state, revision = @rev WHERE id = @id", new { id, state, rev });
    }

    protected async Task CommitAsync(Guid id, DateTimeOffset at)
    {
        var sha = $"{++_sha:x7}e1e1e1";
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            "INSERT INTO work_item_link (id, source_id, link_type, title, url, committed_at) VALUES (@linkId, @id, 'url', @title, @url, @at)",
            new { linkId = Guid.NewGuid(), id, title = $"commit {sha}", url = $"https://git.example.test/acme/empt/commit/{sha}", at });
    }
}

[TestFixture]
public class InspectionMetricsWeeksTests : InspectionMetricsWeeksScenario
{
    protected override bool SprintsEnabled => false;

    // Mutation: in InspectionMetricsView, take the first measured day or the task's week from UTC (or remove 6 days from a week's end).
    [Test]
    public async Task LeadTime_WhenSprintsOffAndTaskEndsSunday_ShouldCountInThatWeek()
    {
        var view = await GetAsync(string.Empty);

        var week = view.Periods.Single(p => p.Name == "Week of 26 Oct");
        (week.StartDate, week.EndDate).ShouldBe((new DateOnly(2026, 10, 26), new DateOnly(2026, 11, 1)));
        week.Dots.Select(d => d.TaskKey).ShouldBe([Sunday]);
    }

    // Mutation: pass TimeZoneInfo.Utc to the lead-time aggregator: TMonday counts in the week of 26 Oct.
    [Test]
    public async Task LeadTime_WhenTaskEndsMondayMorningInViewerZone_ShouldCountInTheNextWeek()
    {
        var view = await GetAsync(string.Empty);

        view.Periods.Single(p => p.Name == "Week of 2 Nov").Dots.Select(d => d.TaskKey).ShouldBe([Monday]);
    }

    // Mutations: start the weeks at the earliest commit (LeadTimeFactsSql.FirstEnd min for max), drop its removed filter or its
    // at-or-after-the-start filter; skip weeks with no task; ignore the resolve when there is no commit.
    [Test]
    public async Task Get_WhenSprintsOff_ShouldSendEveryWeekFromTheFirstMeasuredWork()
    {
        var view = await GetAsync("?range=all");

        view.Cadence.ShouldBe(InspectionCadence.Weeks);
        view.Periods.Select(p => (p.ShortName, p.DatesLabel, p.LeadTime.Tasks, p.InProgress)).ShouldBe(
        [
            ("28 Sep", "28 Sep – 4 Oct", 1, false),
            ("5 Oct", "5 Oct – 11 Oct", 0, false),
            ("12 Oct", "12 Oct – 18 Oct", 0, false),
            ("19 Oct", "19 Oct – 25 Oct", 0, false),
            ("26 Oct", "26 Oct – 1 Nov", 1, false),
            ("2 Nov", "2 Nov – 8 Nov", 1, false),
            ("9 Nov", "9 Nov – 15 Nov", 0, false),
            ("16 Nov", "16 Nov – 22 Nov", 0, true),
        ]);
        view.Periods[0].Dots.Select(d => d.TaskKey).ShouldBe([Resolved]);
        view.Headline.Finished.ShouldNotBeNull().Name.ShouldBe("Week of 9 Nov");
        view.Headline.SoFar.ShouldNotBeNull().Name.ShouldBe("Week of 16 Nov");
        // The week of 28 Sep belongs to Q4: its Sunday is 4 Oct.
        view.Quarters.Select(q => (q.Quarter, q.LeadTime.Tasks, q.PeriodIds.Count)).ShouldBe([("Q4 2026", 3, 8)]);
    }

    [Test]
    public async Task Get_WhenSprintsOff_ShouldShowTheLastSixWeeksByDefault()
    {
        var view = await GetAsync(string.Empty);

        view.Periods.Select(p => p.ShortName).ShouldBe(["12 Oct", "19 Oct", "26 Oct", "2 Nov", "9 Nov", "16 Nov"]);
    }

    // Quality and cost are placed by the same weeks. Mutation: give the quality or cost aggregator the sprints instead.
    [Test]
    public async Task Get_WhenSprintsOff_ShouldGroupBugsAndTokensByWeek()
    {
        var view = await GetAsync("?range=all");

        view.Periods.Select(p => p.Quality!.Escaping).ShouldBe([0, 1, 0, 0, 0, 0, 0, 0]);
        view.Bugs.ShouldNotBeNull().Single().PeriodId.ShouldBe(view.Periods[1].Id);
        var cost = view.Cost.ShouldNotBeNull();
        cost.Periods.Select(p => p.Stats.TokensTotal).ShouldBe([null, null, null, null, 1000L, null, null, null]);
    }

    // The shape the pages draw from, with no date arithmetic. Mutation: change InspectionWeek.IdOf or a week's labels.
    [Test]
    public async Task Get_WhenSprintsOff_ShouldSendAWeekInThePinnedShape()
    {
        using var json = JsonDocument.Parse(await ReadAsync(string.Empty));

        var week = json.RootElement.GetProperty("periods")[0];
        json.RootElement.GetProperty("cadence").GetString().ShouldBe("weeks");
        week.EnumerateObject().Select(p => p.Name).ShouldBe(
            ["id", "name", "shortName", "startDate", "endDate", "datesLabel", "quarter", "inProgress", "leadTime", "dots", "quality"]);
        // 739900 is 12 Oct 2026 as a day number.
        string.Join('|', week.EnumerateObject().Take(8).Select(p => p.Value.ToString())).ShouldBe(
            "000b4a3c-0000-0000-0000-000000000000|Week of 12 Oct|12 Oct|2026-10-12|2026-10-18|12 Oct – 18 Oct|Q4 2026|False");
        week.GetProperty("leadTime").GetProperty("tasks").GetInt32().ShouldBe(0);
        week.GetProperty("leadTime").GetProperty("meanHours").ValueKind.ShouldBe(JsonValueKind.Null);
        week.GetProperty("dots").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task Get_WhenAWeekIsOpened_ShouldSendItWithItsNeighbours()
    {
        var id = InspectionWeek.IdOf(new DateOnly(2026, 11, 2));

        var view = await GetAsync($"?period={id}");

        var detail = view.PeriodDetail.ShouldNotBeNull();
        (detail.PeriodId, detail.Name, detail.DatesLabel).ShouldBe((id, "Week of 2 Nov", "2 Nov – 8 Nov"));
        (detail.Previous!.ShortName, detail.Next!.ShortName).ShouldBe(("26 Oct", "9 Nov"));
        detail.Tasks.Select(t => t.Key).ShouldBe([Monday]);
    }

    // A sprint's id, and a week before the first measured work, are not periods here.
    [TestCase("sprint")]
    [TestCase("earlyWeek")]
    public async Task Get_WhenPeriodIsNotAWeekOfTheProject_ShouldReturnValidation(string kind)
    {
        var id = kind == "sprint" ? SprintId : InspectionWeek.IdOf(new DateOnly(2026, 9, 14));

        using var response = await Api.GetAsync($"api/projects/{Empt}/inspection-metrics?period={id}");

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        (error.Code, error.Field, error.Error).ShouldBe((ApiErrorCodes.Validation, "period", "Period must be one of the project's weeks."));
    }
}

[TestFixture]
public class InspectionMetricsSprintsOnTests : InspectionMetricsWeeksScenario
{
    protected override bool SprintsEnabled => true;

    // The same history with sprints on. Mutation: build weeks whatever the setting.
    [Test]
    public async Task Inspection_WhenSprintsOn_ShouldBeUnchanged()
    {
        var view = await GetAsync($"?period={SprintId}");

        view.Cadence.ShouldBe(InspectionCadence.Sprints);
        view.Periods.Select(p => (p.Id, p.Name, p.ShortName, p.DatesLabel)).ShouldBe([(SprintId, "Sprint 1", "S1", "26 Oct – 6 Nov")]);
        view.PeriodDetail.ShouldNotBeNull().Tasks.Select(t => t.Key).ShouldBe([Sunday, Monday], ignoreOrder: true);
    }
}
