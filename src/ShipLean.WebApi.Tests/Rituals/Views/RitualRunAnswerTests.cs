using System.Net;
using System.Text.Json.Nodes;
using Dapper;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Rituals;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace ShipLean.WebApi.Tests.Rituals.Views;

// One run, and an admin's seen, reply and stop on it.
[TestFixture]
public class RitualRunAnswerTests : RitualViewsFixture
{
    private static readonly DateTimeOffset At = new(2026, 3, 2, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Future = new(2030, 3, 4, 19, 0, 0, TimeSpan.Zero);

    public sealed record Waiting(Arranged Project, Guid Ritual, Guid Run, Guid Session);

    private async Task<Waiting> ArrangeRunAsync(string sessionState = "inputRequired")
    {
        var project = await ArrangeAsync();
        await using var connection = await OpenDatabaseAsync();
        var ritual = await RitualAsync(connection, project.ProjectId);
        var (run, session) = await RitualSeeds.InsertStartedRunAsync(connection, ritual, project.ConnectionId, sessionState, scheduledFor: At, createdAt: At);
        await AddActivityAsync(connection, session, "elicitation", "Is 3.2 released?", At.AddMinutes(1));
        return new Waiting(project, ritual, run, session);
    }

    private static string RunUrl(Waiting w, string tail = "") => Url(w.Project.ProjectId, $"/{w.Ritual}/runs/{w.Run}{tail}");

    private static AgentSessionDto SessionDto(Guid id) => new(
        id, "agent-relay", Guid.Empty, "inputRequired", true, false, At, "4h ago", At, "4h ago", null, [], [], [], null, null, null, null, []);

    [Test]
    public async Task Run_WhenWaitingForAnAnswer_ShouldCarryTheQuestionTheSessionAndWhoItActsAs()
    {
        var w = await ArrangeRunAsync();
        Reads.OnRead = (id, _) => SessionDto(id);

        var detail = await GetAsync(RunUrl(w));

        (detail["run"]!["state"]!.GetValue<string>(), detail["question"]!.GetValue<string>(), detail["closingMessage"], detail["actsAsName"]!.GetValue<string>(), detail["session"]!["id"]!.GetValue<Guid>())
            .ShouldBe(("needsInput", "Is 3.2 released?", null, "Joel Dickson", w.Session));
    }

    [Test]
    public async Task Run_WhenCompleted_ShouldCarryTheClosingMessageAndNoQuestion()
    {
        var w = await ArrangeRunAsync("completed");
        await using (var connection = await OpenDatabaseAsync())
        {
            await AddActivityAsync(connection, w.Session, "response", "Nothing is behind.", At.AddMinutes(9));
        }

        var detail = await GetAsync(RunUrl(w));

        (detail["question"], detail["closingMessage"]!.GetValue<string>(), detail["run"]!["text"]!.GetValue<string>()).ShouldBe((null, "Nothing is behind.", "Nothing is behind."));
    }

    [Test]
    public async Task Run_ShouldAskTheSessionReadsAsTheViewersRole()
    {
        var w = await ArrangeRunAsync();

        await GetAsync(RunUrl(w));
        await GetAsync(RunUrl(w), Api.ActingAs(TestUser.Mei));

        Reads.Calls.Where(c => (Guid)c.Arguments[0]! == w.Session).Select(c => (ProjectRole)c.Arguments[1]!).ShouldBe([ProjectRole.Admin, ProjectRole.Member]);
    }

    [Test]
    public async Task Run_WhenSkippedOrBlocked_ShouldHaveNoSessionAndNeverAskTheReads()
    {
        var project = await ArrangeAsync();
        Guid ritual, run;
        await using (var connection = await OpenDatabaseAsync())
        {
            ritual = await new RitualSeeds(project.ProjectId).WithNextDueAt(Future).InsertAsync(connection);
            run = await RitualSeeds.InsertRunAsync(connection, ritual, "skipped", "stillRunning", createdAt: At);
        }

        var readsBefore = Reads.Calls.Count;
        var detail = await GetAsync(Url(project.ProjectId, $"/{ritual}/runs/{run}"));

        (detail["session"], detail["question"], detail["nextDueLabel"]!.GetValue<string>(), Reads.Calls.Count - readsBefore).ShouldBe((null, null, "Mon 4 Mar 19:00", 0));
    }

    [Test]
    public async Task Run_WhenTheRitualIsOff_ShouldHaveNoNextDueLabel()
    {
        var project = await ArrangeAsync();
        Guid ritual, run;
        await using (var connection = await OpenDatabaseAsync())
        {
            ritual = await new RitualSeeds(project.ProjectId).WithEnabled(false).InsertAsync(connection);
            run = await RitualSeeds.InsertRunAsync(connection, ritual, "skipped", "stillRunning", createdAt: At);
        }

        var detail = await GetAsync(Url(project.ProjectId, $"/{ritual}/runs/{run}"));

        detail["nextDueLabel"].ShouldBeNull();
    }

    [Test]
    public async Task Seen_ShouldMarkTheRunAndEveryOlderRunAndLeaveANewerOne()
    {
        var project = await ArrangeAsync();
        Guid ritual;
        Guid[] runs;
        await using (var connection = await OpenDatabaseAsync())
        {
            ritual = await RitualAsync(connection, project.ProjectId);
            runs =
            [
                await RitualSeeds.InsertRunAsync(connection, ritual, "blocked", "noConnection", createdAt: At),
                await RitualSeeds.InsertRunAsync(connection, ritual, "blocked", "noRepository", createdAt: At.AddHours(1)),
                await RitualSeeds.InsertRunAsync(connection, ritual, "blocked", "ritualsOff", createdAt: At.AddHours(2)),
                await RitualSeeds.InsertRunAsync(connection, ritual, "blocked", "noConnection", createdAt: At.AddHours(3)),
            ];
        }

        using var response = await Api.PostJsonAsync(Url(project.ProjectId, $"/{ritual}/runs/{runs[1]}/seen"));

        var unseen = (await RunsAsync(project.ProjectId, ritual)).ToDictionary(r => r!["id"]!.GetValue<Guid>(), r => r!["unseen"]!.GetValue<bool>());
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        runs.Select(r => unseen[r]).ShouldBe([false, false, true, true]);
    }

    [Test]
    public async Task Seen_ShouldRecordWhoOpenedItOnceAndAnnounceTheChange()
    {
        var project = await ArrangeAsync();
        Guid ritual, run;
        await using (var connection = await OpenDatabaseAsync())
        {
            ritual = await RitualAsync(connection, project.ProjectId);
            run = await RitualSeeds.InsertRunAsync(connection, ritual, "blocked", "noConnection", createdAt: At);
        }

        var published = new List<ProjectEvent>();
        using var subscription = Host.Services.GetRequiredService<IProjectEvents>().Subscribe(project.ProjectId, e =>
        {
            lock (published)
            {
                published.Add(e);
            }

            return Task.CompletedTask;
        });
        using var first = await Api.PostJsonAsync(Url(project.ProjectId, $"/{ritual}/runs/{run}/seen"));

        string? firstSeen;
        await using (var connection = await OpenDatabaseAsync())
        {
            firstSeen = await connection.QuerySingleAsync<string>("SELECT seen_by::text || ' ' || seen_at::text FROM ritual_run WHERE id = @run", new { run });
        }

        using var second = await Api.ActingAs(TestUser.Priya).PostJsonAsync(Url(project.ProjectId, $"/{ritual}/runs/{run}/seen"));

        await using var again = await OpenDatabaseAsync();
        (await again.QuerySingleAsync<string>("SELECT seen_by::text || ' ' || seen_at::text FROM ritual_run WHERE id = @run", new { run })).ShouldBe(firstSeen);
        firstSeen.ShouldStartWith(SeedIds.Users.Joel.ToString());
        lock (published)
        {
            published.OfType<RitualChanged>().Select(e => e.RitualId).ShouldBe([ritual]);
        }
    }

    [Test]
    public async Task Reply_WhenWaiting_ShouldPassTheTextToTheSessionAsTheCurrentUser()
    {
        var w = await ArrangeRunAsync();

        using var response = await Api.PostJsonAsync(RunUrl(w, "/reply"), new { text = "3.2 is released." });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Sessions.Calls.Where(c => c.Method == "ReplyAsync" && (Guid)c.Arguments[0]! == w.Session).Select(c => ((Guid)c.Arguments[1]!, (string)c.Arguments[2]!))
            .ShouldBe([(SeedIds.Users.Joel, "3.2 is released.")]);
    }

    [Test]
    public async Task Reply_WhenTheSessionIsNotWaiting_ShouldBeAConflict()
    {
        var w = await ArrangeRunAsync("completed");
        Sessions.OnReply = (id, _, _) => id != w.Session;

        using var response = await Api.PostJsonAsync(RunUrl(w, "/reply"), new { text = "Too late." });

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict)).Code.ShouldBe(ApiErrorCodes.Conflict);
    }

    [Test]
    public async Task Reply_WhenTheRunNeverStartedASession_ShouldBeAConflictWithoutAskingTheSessions()
    {
        var project = await ArrangeAsync();
        Guid ritual, run;
        await using (var connection = await OpenDatabaseAsync())
        {
            ritual = await RitualAsync(connection, project.ProjectId);
            run = await RitualSeeds.InsertRunAsync(connection, ritual, "skipped", "stillRunning", createdAt: At);
        }

        using var response = await Api.PostJsonAsync(Url(project.ProjectId, $"/{ritual}/runs/{run}/reply"), new { text = "Hello." });

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict)).Code.ShouldBe(ApiErrorCodes.Conflict);
        Sessions.Calls.Count(c => c.Method == "ReplyAsync" && c.Arguments[2] as string == "Hello.").ShouldBe(0);
    }

    [TestCase("", true)]
    [TestCase("   ", true)]
    public async Task Reply_WhenEmpty_ShouldBeAValidationError(string text, bool _)
    {
        var w = await ArrangeRunAsync();

        using var response = await Api.PostJsonAsync(RunUrl(w, "/reply"), new { text });

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        (error.Code, error.Field).ShouldBe((ApiErrorCodes.Validation, "text"));
    }

    [Test]
    public async Task Reply_WhenTooLong_ShouldBeAValidationErrorAndAtTheLimitShouldPass()
    {
        var w = await ArrangeRunAsync();

        using var tooLong = await Api.PostJsonAsync(RunUrl(w, "/reply"), new { text = new string('a', 20_001) });
        using var atLimit = await Api.PostJsonAsync(RunUrl(w, "/reply"), new { text = new string('a', 20_000) });

        var error = await ApiClient.ReadApiErrorAsync(tooLong, HttpStatusCode.BadRequest);
        (error.Code, error.Field, atLimit.StatusCode).ShouldBe((ApiErrorCodes.Validation, "text", HttpStatusCode.NoContent));
        Sessions.Calls.Count(c => c.Method == "ReplyAsync" && c.Arguments[2] is string { Length: 20_001 }).ShouldBe(0);
    }

    [Test]
    public async Task Stop_WhenLive_ShouldAskTheSessionToStopAsTheCurrentUser()
    {
        var w = await ArrangeRunAsync("working");

        using var response = await Api.PostJsonAsync(RunUrl(w, "/stop"));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Sessions.Calls.Where(c => c.Method == "StopAsync" && (Guid)c.Arguments[0]! == w.Session).Select(c => (Guid)c.Arguments[1]!).ShouldBe([SeedIds.Users.Joel]);
    }

    [Test]
    public async Task Stop_WhenTheRunHasEnded_ShouldBeAConflict()
    {
        var w = await ArrangeRunAsync("completed");
        Sessions.OnStop = (id, _) => id != w.Session;

        using var response = await Api.PostJsonAsync(RunUrl(w, "/stop"));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict)).Code.ShouldBe(ApiErrorCodes.Conflict);
    }

    [Test]
    public async Task Stop_WhenTheRunNeverStartedASession_ShouldBeAConflict()
    {
        var project = await ArrangeAsync();
        Guid ritual, run;
        await using (var connection = await OpenDatabaseAsync())
        {
            ritual = await RitualAsync(connection, project.ProjectId);
            run = await RitualSeeds.InsertRunAsync(connection, ritual, "blocked", "noConnection", createdAt: At);
        }

        using var response = await Api.PostJsonAsync(Url(project.ProjectId, $"/{ritual}/runs/{run}/stop"));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict)).Code.ShouldBe(ApiErrorCodes.Conflict);
    }

    [Test]
    public async Task Member_ShouldReadEverythingAndBeForbiddenToAnswerStopOrMarkSeen()
    {
        var w = await ArrangeRunAsync();
        var mei = Api.ActingAs(TestUser.Mei);

        var list = await GetAsync(Url(w.Project.ProjectId), mei);
        var runs = await RunsAsync(w.Project.ProjectId, w.Ritual, mei);
        var detail = await GetAsync(RunUrl(w), mei);
        var refused = new List<string>();
        foreach (var (tail, body) in new (string, object?)[] { ("/seen", null), ("/reply", new { text = "Hi." }), ("/stop", null) })
        {
            using var response = await mei.PostJsonAsync(RunUrl(w, tail), body);
            refused.Add((await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code);
        }

        await using var connection = await OpenDatabaseAsync();
        var seenAt = await connection.QuerySingleAsync<DateTimeOffset?>("SELECT seen_at FROM ritual_run WHERE id = @run", new { run = w.Run });
        (list["rituals"]!.AsArray().Count, runs.Count, detail["run"]!["id"]!.GetValue<Guid>(), seenAt).ShouldBe((1, 1, w.Run, null));
        refused.ShouldBe([ApiErrorCodes.Forbidden, ApiErrorCodes.Forbidden, ApiErrorCodes.Forbidden]);
        Sessions.Calls.Count(c => c.Method is "ReplyAsync" or "StopAsync" && c.Arguments[0] is Guid id && id == w.Session).ShouldBe(0);
    }

    public sealed record Route(string Name, string Method, Func<Waiting, string> Path)
    {
        public override string ToString() => Name;
    }

    private static IEnumerable<Route> Routes() =>
    [
        new("list", "GET", w => Url(w.Project.ProjectId)),
        new("mark", "GET", w => Url(w.Project.ProjectId, "/mark")),
        new("get", "GET", w => Url(w.Project.ProjectId, $"/{w.Ritual}")),
        new("runs", "GET", w => Url(w.Project.ProjectId, $"/{w.Ritual}/runs")),
        new("run", "GET", w => RunUrl(w)),
        new("seen", "POST", w => RunUrl(w, "/seen")),
        new("reply", "POST", w => RunUrl(w, "/reply")),
        new("stop", "POST", w => RunUrl(w, "/stop")),
    ];

    public static IEnumerable<TestCaseData> AllRoutes() => Routes().Select(r => new TestCaseData(r).SetArgDisplayNames(r.Name));

    public static IEnumerable<TestCaseData> RoutesOfARitual() => Routes().Where(r => r.Name is not ("list" or "mark")).Select(r => new TestCaseData(r).SetArgDisplayNames(r.Name));

    private Task<HttpResponseMessage> SendAsync(Route route, string url)
    {
        object? body = route.Name == "reply" ? new { text = "Hi." } : null;
        return route.Method == "GET" ? Api.GetAsync(url) : Api.PostJsonAsync(url, body);
    }

    [TestCaseSource(nameof(AllRoutes))]
    public async Task Route_WhenRitualsAreOff_ShouldBeRitualsDisabled(Route route)
    {
        var w = await ArrangeRunAsync();
        await using (var connection = await OpenDatabaseAsync())
        {
            await ProjectRituals.SetEnabledAsync(connection, w.Project.ProjectId, enabled: false);
        }

        using var response = await SendAsync(route, route.Path(w));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.RitualsDisabled);
    }

    [TestCaseSource(nameof(RoutesOfARitual))]
    public async Task Route_WhenTheRitualIsUnknown_ShouldBeNotFound(Route route)
    {
        var w = await ArrangeRunAsync();
        var unknown = Guid.NewGuid();

        using var response = await SendAsync(route, route.Path(w).Replace(w.Ritual.ToString(), unknown.ToString(), StringComparison.Ordinal));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [TestCaseSource(nameof(RoutesOfARitual))]
    public async Task Route_WhenTheRitualBelongsToAnotherProject_ShouldBeNotFound(Route route)
    {
        var w = await ArrangeRunAsync();
        var other = await ArrangeAsync();

        using var response = await SendAsync(route, route.Path(w).Replace(w.Project.ProjectId.ToString(), other.ProjectId.ToString(), StringComparison.Ordinal));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [TestCase("run")]
    [TestCase("seen")]
    [TestCase("reply")]
    [TestCase("stop")]
    public async Task Route_WhenTheRunIsUnknownOrOfAnotherRitual_ShouldBeNotFound(string name)
    {
        var w = await ArrangeRunAsync();
        Guid otherRitual, otherRun;
        await using (var connection = await OpenDatabaseAsync())
        {
            otherRitual = await RitualAsync(connection, w.Project.ProjectId, "Another");
            otherRun = await RitualSeeds.InsertRunAsync(connection, otherRitual, "skipped", "stillRunning", createdAt: At);
        }

        var route = Routes().Single(r => r.Name == name);
        using var unknown = await SendAsync(route, route.Path(w).Replace(w.Run.ToString(), Guid.NewGuid().ToString(), StringComparison.Ordinal));
        using var elsewhere = await SendAsync(route, route.Path(w).Replace(w.Run.ToString(), otherRun.ToString(), StringComparison.Ordinal));

        ((await ApiClient.ReadApiErrorAsync(unknown, HttpStatusCode.NotFound)).Code, (await ApiClient.ReadApiErrorAsync(elsewhere, HttpStatusCode.NotFound)).Code)
            .ShouldBe((ApiErrorCodes.NotFound, ApiErrorCodes.NotFound));
    }

    [Test]
    public async Task Runs_WhenBeforeIsNotARunOfTheRitual_ShouldBeNotFound()
    {
        var w = await ArrangeRunAsync();

        using var response = await Api.GetAsync(Url(w.Project.ProjectId, $"/{w.Ritual}/runs?before={Guid.NewGuid()}"));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Route_WhenOutsideTheProject_ShouldBeNotFound()
    {
        var w = await ArrangeRunAsync();

        using var response = await Api.ActingAs(TestUser.Kai).GetAsync(RunUrl(w));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }
}
