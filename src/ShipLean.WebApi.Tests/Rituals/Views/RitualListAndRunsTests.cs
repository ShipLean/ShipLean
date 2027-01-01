using System.Diagnostics;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Identity;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Identity;

namespace ShipLean.WebApi.Tests.Rituals.Views;

// The list, the pages of runs, the labels in two viewers' zones and the number of queries the list makes.
[TestFixture]
public class RitualListAndRunsTests : RitualViewsFixture
{
    private const string NewYork = "America/New_York";

    // 19:00 UTC on Monday 4 March 2030 is Tuesday 02:00 in Bangkok and Monday 14:00 in New York; 19:00 UTC on Monday 2 March 2026 likewise a year of old.
    private static readonly DateTimeOffset Future = new(2030, 3, 4, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Past = new(2026, 3, 2, 19, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task List_ShouldOrderByNextRunThenTheOnesThatAreOffByName()
    {
        var project = await ArrangeAsync();
        await using var connection = await OpenDatabaseAsync();
        var later = await new RitualSeeds(project.ProjectId).WithName("Later").WithNextDueAt(Future.AddDays(2)).InsertAsync(connection);
        var sooner = await new RitualSeeds(project.ProjectId).WithName("Zebra sooner").WithNextDueAt(Future).InsertAsync(connection);
        var offB = await new RitualSeeds(project.ProjectId).WithName("beta off").WithEnabled(false).InsertAsync(connection);
        var offA = await new RitualSeeds(project.ProjectId).WithName("Alpha off").WithEnabled(false).InsertAsync(connection);

        var list = await GetAsync(Url(project.ProjectId));

        list["rituals"]!.AsArray().Select(r => r!["id"]!.GetValue<Guid>()).ShouldBe([sooner, later, offA, offB]);
    }

    [Test]
    public async Task List_ShouldTellWhetherTheProjectHasALiveConnection()
    {
        var withConnection = await ArrangeAsync();
        var without = await ArrangeAsync(withConnection: false);

        var (a, b) = (await GetAsync(Url(withConnection.ProjectId)), await GetAsync(Url(without.ProjectId)));

        (a["connectionMissing"]!.GetValue<bool>(), b["connectionMissing"]!.GetValue<bool>()).ShouldBe((false, true));
    }

    [Test]
    public async Task List_ShouldShowEachRitualsNewestRunAndNoRunForANewOne()
    {
        var project = await ArrangeAsync();
        await using var connection = await OpenDatabaseAsync();
        var busy = await new RitualSeeds(project.ProjectId).WithName("Busy").WithNextDueAt(Future).InsertAsync(connection);
        var fresh = await new RitualSeeds(project.ProjectId).WithName("Fresh").WithNextDueAt(Future.AddDays(1)).InsertAsync(connection);
        await RitualSeeds.InsertRunAsync(connection, busy, "skipped", "stillRunning", createdAt: Past);
        var newest = await RitualSeeds.InsertRunAsync(connection, busy, "skipped", "waitingForAnswer", createdAt: Past.AddDays(1));

        var list = await GetAsync(Url(project.ProjectId));

        var rows = list["rituals"]!.AsArray();
        (rows[0]!["lastRun"]!["id"]!.GetValue<Guid>(), rows[0]!["lastRun"]!["text"]!.GetValue<string>(), rows[1]!["id"]!.GetValue<Guid>(), rows[1]!["lastRun"])
            .ShouldBe((newest, "The last run was waiting for an answer.", fresh, null));
    }

    [Test]
    public async Task Runs_ShouldPageTwentyAtATimeNewestFirstEvenWhenTwoRunsShareACreationTime()
    {
        var project = await ArrangeAsync();
        Guid ritual;
        var created = new List<(Guid Id, DateTimeOffset At)>();
        await using (var connection = await OpenDatabaseAsync())
        {
            ritual = await RitualAsync(connection, project.ProjectId);
            for (var i = 0; i < 22; i++)
            {
                // The 20th and 21st newest share their time, so the page boundary falls between two runs of one instant.
                var at = Past.AddMinutes(-(i switch { 20 => 19, _ => i }));

                created.Add((await RitualSeeds.InsertRunAsync(connection, ritual, "skipped", "stillRunning", scheduledFor: Past.AddDays(-i - 1), createdAt: at), at));
            }
        }

        var expected = created.OrderByDescending(r => r.At).ThenByDescending(r => r.Id).Select(r => r.Id).ToList();
        var first = await GetAsync(Url(project.ProjectId, $"/{ritual}/runs"));
        var before = first["nextBefore"]!.GetValue<Guid>();
        var second = await GetAsync(Url(project.ProjectId, $"/{ritual}/runs?before={before}"));

        var ids = first["runs"]!.AsArray().Concat(second["runs"]!.AsArray()).Select(r => r!["id"]!.GetValue<Guid>()).ToList();
        (first["runs"]!.AsArray().Count, second["runs"]!.AsArray().Count, before, second["nextBefore"]).ShouldBe((20, 2, expected[19], null));
        ids.ShouldBe(expected);
    }

    [Test]
    public async Task Runs_WhenExactlyOnePageLong_ShouldHaveNoNextPage()
    {
        var project = await ArrangeAsync();
        Guid ritual;
        await using (var connection = await OpenDatabaseAsync())
        {
            ritual = await RitualAsync(connection, project.ProjectId);
            for (var i = 0; i < 20; i++)
            {
                await RitualSeeds.InsertRunAsync(connection, ritual, "skipped", "stillRunning", createdAt: Past.AddMinutes(-i));
            }
        }

        var page = await GetAsync(Url(project.ProjectId, $"/{ritual}/runs"));

        (page["runs"]!.AsArray().Count, page["nextBefore"]).ShouldBe((20, null));
    }

    public sealed record ZoneCase(string Zone, string City, string NextDue, string NextDueUtc, string DueLabel, string StartedBy)
    {
        public override string ToString() => City;
    }

    public static IEnumerable<TestCaseData> Zones() =>
    [
        new TestCaseData(new ZoneCase(ViewerZoneTestData.BangkokId, "Bangkok", "Tue 5 Mar 02:00", "Mon 19:00 UTC", "Tue 3 Mar 02:00", "Schedule, at 07:40")).SetArgDisplayNames("Bangkok"),
        new TestCaseData(new ZoneCase(NewYork, "New York", "Mon 4 Mar 14:00", "19:00 UTC", "Mon 2 Mar 14:00", "Schedule, at 19:40")).SetArgDisplayNames("New York"),
    ];

    [TestCaseSource(nameof(Zones))]
    public async Task Labels_ForAViewerInAZone_ShouldBeInThatZone(ZoneCase expected)
    {
        var (zone, city, nextDue, nextDueUtc, dueLabel, startedBy) = expected;
        var project = await ArrangeAsync();
        await ViewerZoneArrange.SetAsync(Api, TestUser.Joel, zone);
        Guid ritual;
        await using (var connection = await OpenDatabaseAsync())
        {
            ritual = await new RitualSeeds(project.ProjectId).WithNextDueAt(Future).InsertAsync(connection);
            var (_, session) = await RitualSeeds.InsertStartedRunAsync(connection, ritual, project.ConnectionId, "completed", scheduledFor: Past, createdAt: Past.AddMinutes(340));
            await AddActivityAsync(connection, session, "response", "Done.", Past.AddMinutes(350));
        }

        var list = await GetAsync(Url(project.ProjectId));
        var runs = await RunsAsync(project.ProjectId, ritual);
        var detail = await GetAsync(Url(project.ProjectId, $"/{ritual}"));

        var row = list["rituals"]![0]!;
        (list["zoneLabel"]!.GetValue<string>(), row["nextDueLabel"]!.GetValue<string>(), row["nextDueUtcLabel"]!.GetValue<string>(), row["lastRun"]!["atLabel"]!.GetValue<string>())
            .ShouldBe((city, nextDue, nextDueUtc, dueLabel));
        (runs[0]!["dueLabel"]!.GetValue<string>(), runs[0]!["startedByLabel"]!.GetValue<string>(), detail["zoneLabel"]!.GetValue<string>()).ShouldBe((dueLabel, startedBy, city));
    }

    [Test]
    public async Task List_ShouldUseTheScheduleServiceToDescribeEachCronInTheViewersZone()
    {
        var project = await ArrangeAsync();
        await ViewerZoneArrange.SetAsync(Api, TestUser.Joel, ViewerZoneTestData.BangkokId);
        Schedules.OnDescribe = (cron, _, zone) => $"{cron} in {zone.Id}";
        await using var connection = await OpenDatabaseAsync();
        await new RitualSeeds(project.ProjectId).WithCron("0 19 * * 0-4").InsertAsync(connection);

        var list = await GetAsync(Url(project.ProjectId));

        list["rituals"]![0]!["scheduleText"]!.GetValue<string>().ShouldBe("0 19 * * 0-4 in Asia/Bangkok");
    }

    [Test]
    public async Task Detail_ShouldDescribeTheRitualItsConnectionItsAuthorAndItsRuns()
    {
        var project = await ArrangeAsync();
        await ViewerZoneArrange.SetAsync(Api, TestUser.Joel, ViewerZoneTestData.BangkokId);
        Schedules.OnDescribe = (_, _, _) => "Weekdays at 02:00";
        Schedules.OnPreview = (_, _, _) => new(null, "0 19 * * 0-4", "Weekdays at 02:00", [Future, Future.AddDays(1), Future.AddDays(2), Future.AddDays(3), Future.AddDays(4)]);
        Guid ritual;
        await using (var connection = await OpenDatabaseAsync())
        {
            ritual = await new RitualSeeds(project.ProjectId).WithName("Nightly dependency check").WithPrompt("Check the packages.").WithNextDueAt(Future).WithSavedBy(SeedIds.Users.Priya).InsertAsync(connection);
            await connection.ExecuteAsync("UPDATE ritual SET saved_at = @at WHERE id = @ritual", new { at = Past, ritual });
            await RitualSeeds.InsertRunAsync(connection, ritual, "skipped", "stillRunning", createdAt: Past.AddDays(10));
            await RitualSeeds.InsertRunAsync(connection, ritual, "skipped", "stillRunning", createdAt: Past.AddDays(11));
        }

        var detail = await GetAsync(Url(project.ProjectId, $"/{ritual}"));

        detail["id"]!.GetValue<Guid>().ShouldBe(ritual);
        (detail["name"]!.GetValue<string>(), detail["prompt"]!.GetValue<string>(), detail["enabled"]!.GetValue<bool>(), detail["canManage"]!.GetValue<bool>(), detail["scheduleText"]!.GetValue<string>(), detail["cron"]!.GetValue<string>())
            .ShouldBe(("Nightly dependency check", "Check the packages.", true, true, "Weekdays at 02:00", "0 19 * * 0-4"));
        var next = detail["nextRuns"]!.AsArray();
        (next.Count, next[0]!["label"]!.GetValue<string>(), next[0]!["utcLabel"]!.GetValue<string>(), next[1]!["label"]!.GetValue<string>(), next[0]!["at"]!.GetValue<DateTimeOffset>())
            .ShouldBe((3, "Tue 5 Mar 02:00", "4 Mar 19:00 UTC", "Wed 6 Mar 02:00", Future));
        var runsAs = detail["runsAs"]!;
        (runsAs["id"]!.GetValue<Guid>(), runsAs["name"]!.GetValue<string>(), runsAs["isMember"]!.GetValue<bool>(), runsAs["savedLabel"]!.GetValue<string>()).ShouldBe((SeedIds.Users.Priya, "Priya Shah", true, ShortDay(Past)));
        (runsAs["initials"]!.GetValue<string>(), runsAs["avatarColour"]!.GetValue<string>()).ShouldBe(("PS", "#2f7fd8"));
        // The seed gives Priya a photo.
        runsAs["photoUrl"]!.GetValue<string>().ShouldStartWith($"/api/users/{SeedIds.Users.Priya}/photo?v=");
        (detail["connection"]!["name"]!.GetValue<string>(), detail["connection"]!["isDefault"]!.GetValue<bool>(), detail["runCount"]!.GetValue<int>(), detail["firstRunLabel"]!.GetValue<string>())
            .ShouldBe((project.ConnectionName, true, 2, ShortDay(Past.AddDays(10))));
    }

    [Test]
    public async Task Detail_WhenTheRitualHasItsOwnConnectionAndItsAuthorLeft_ShouldSayBoth()
    {
        var project = await ArrangeAsync();
        Guid ritual;
        string own;
        await using (var connection = await OpenDatabaseAsync())
        {
            var ownId = await AgentSessionSeeds.InsertConnectionAsync(connection);
            own = await connection.QuerySingleAsync<string>("SELECT name FROM agent_connection WHERE id = @ownId", new { ownId });
            ritual = await new RitualSeeds(project.ProjectId).WithConnection(ownId).WithSavedBy(SeedIds.Users.Sam).InsertAsync(connection);
            await connection.ExecuteAsync("UPDATE app_user SET avatar_photo_blob = 'photo', photo_version = 3 WHERE id = @sam", new { sam = SeedIds.Users.Sam });
        }

        var detail = await GetAsync(Url(project.ProjectId, $"/{ritual}"));

        (detail["connection"]!["name"]!.GetValue<string>(), detail["connection"]!["isDefault"]!.GetValue<bool>(), detail["runsAs"]!["isMember"]!.GetValue<bool>(), detail["runCount"]!.GetValue<int>(), detail["firstRunLabel"])
            .ShouldBe((own, false, false, 0, null));
        // The person who left still has their avatar.
        var runsAs = detail["runsAs"]!;
        (runsAs["initials"]!.GetValue<string>(), runsAs["avatarColour"]!.GetValue<string>(), runsAs["photoUrl"]!.GetValue<string>())
            .ShouldBe(("SR", "#c9611a", $"/api/users/{SeedIds.Users.Sam}/photo?v=3"));
    }

    [Test]
    public async Task Detail_WhenTheRitualIsOff_ShouldHaveNoNextRuns()
    {
        var project = await ArrangeAsync();
        Guid ritual;
        await using (var connection = await OpenDatabaseAsync())
        {
            ritual = await new RitualSeeds(project.ProjectId).WithEnabled(false).InsertAsync(connection);
        }

        var detail = await GetAsync(Url(project.ProjectId, $"/{ritual}"));

        (detail["enabled"]!.GetValue<bool>(), detail["nextRuns"]!.AsArray().Count).ShouldBe((false, 0));
    }

    [Test]
    public async Task List_ShouldMakeTheSameNumberOfQueriesForTwoRitualsAsForTwenty()
    {
        var few = await ArrangeAsync();
        var many = await ArrangeAsync();
        await SeedRitualsAsync(few, 2);
        await SeedRitualsAsync(many, 20);

        var forFew = await CountQueriesAsync(Url(few.ProjectId));
        var forMany = await CountQueriesAsync(Url(many.ProjectId));

        // The access check, the gate, the list and the connection check at least.
        (forFew >= 4, forMany).ShouldBe((true, forFew));
    }

    // The Bangkok date of an instant the way a short day reads: "13 Mar" in this year, with the year in another.
    private static string ShortDay(DateTimeOffset value)
    {
        var bangkok = TimeZoneInfo.FindSystemTimeZoneById(ViewerZoneTestData.BangkokId);
        var day = TimeZoneInfo.ConvertTime(value, bangkok);
        return day.ToString(day.Year == TimeZoneInfo.ConvertTime(TimeProvider.System.GetUtcNow(), bangkok).Year ? "d MMM" : "d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task SeedRitualsAsync(Arranged project, int count)
    {
        await using var connection = await OpenDatabaseAsync();
        for (var i = 0; i < count; i++)
        {
            var ritual = await new RitualSeeds(project.ProjectId).WithName($"Ritual {i}").InsertAsync(connection);
            var (_, session) = await RitualSeeds.InsertStartedRunAsync(connection, ritual, project.ConnectionId, "working");
            await AddActivityAsync(connection, session, "thought", "Working on it", Past);
        }
    }

    // The Npgsql commands that ran in this request's trace, counted by the activities the driver starts for them. The listener hears the whole
    // process, also other tests reading their own list, so the request carries a trace started here and only that one is counted. Opening a
    // connection has an activity without a query text. The signed-in user is cached for a minute: forgotten first, every count reads it once.
    private async Task<int> CountQueriesAsync(string url)
    {
        var commands = new System.Collections.Concurrent.ConcurrentBag<ActivityTraceId>();
        using var listener = new ActivityListener
        {
            // The request needs an activity of its own for the commands inside it to share a trace.
            ShouldListenTo = source => source.Name is "Npgsql" or "Microsoft.AspNetCore",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (activity.Source.Name == "Npgsql" && activity.GetTagItem("db.query.text") is not null)
                {
                    commands.Add(activity.TraceId);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);

        Host.Services.GetRequiredService<UserSessions>().Forget(SeedIds.Users.Joel);
        using var request = new Activity(nameof(CountQueriesAsync)).Start();
        await GetAsync(url);

        return commands.Count(trace => trace == request.TraceId);
    }
}
