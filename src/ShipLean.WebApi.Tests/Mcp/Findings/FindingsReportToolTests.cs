using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Findings.Report;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Findings;

// What findings_report counts and refuses. The clock stands still, so "days ago" is exact.
[TestFixture]
public class FindingsReportToolTests : McpFixture
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(DateTimeOffset.UnixEpoch.AddDays(20_000).UtcDateTime));
    private NpgsqlConnection _connection = null!;

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.AddSingleton<TimeProvider>(_clock);
    };

    [SetUp]
    public async Task OpenConnection() => _connection = await OpenDatabaseAsync();

    [TearDown]
    public async Task CloseConnection() => await _connection.DisposeAsync();

    private Task<ReportedProject> ProjectAsync()
        => ReportedProject.CreateAsync(_connection, _clock.GetUtcNow(), (SeedIds.Users.Joel, ProjectRole.Member));

    private async Task<McpReply> AskAsync(ReportedProject project, object? arguments = null)
    {
        var json = JsonSerializer.SerializeToNode(arguments ?? new { })!.AsObject();
        json["project"] = project.Key;
        var token = await TokenAsync(TestUser.Joel, ReadOnly);
        return await CallToolAsync(token, "findings_report", json.ToJsonString());
    }

    private async Task<(JsonElement Report, string Summary)> ReportAsync(ReportedProject project, object? arguments = null)
    {
        var reply = await AskAsync(project, arguments);
        reply.IsToolError().ShouldBeFalse(reply.ResultText());
        return (reply.Structured(), reply.ResultText().Split('\n')[0]);
    }

    private async Task<(string? Code, string? Field)> RefusalAsync(ReportedProject project, object arguments)
    {
        var reply = await AskAsync(project, arguments);
        reply.IsToolError().ShouldBeTrue();
        var error = reply.Structured().GetProperty("error");
        return (error.GetProperty("code").GetString(), error.TryGetProperty("field", out var field) ? field.GetString() : null);
    }

    // name source people uses uses_before number_total
    private static string[] Rows(JsonElement report)
        => [.. report.GetProperty("names").EnumerateArray().Select(row => string.Join(' ', new[] { "name", "source", "people", "uses", "uses_before", "number_total" }
            .Select(field => row.GetProperty(field).GetRawText().Trim('"'))))];

    [Test]
    public async Task FindingsReport_WhenAWebNameAndAToolAreListed_ShouldAddThemUp()
    {
        var project = await ProjectAsync();
        await project.SentAsync("deck.created", person: "a");
        await project.SentAsync("deck.created", person: "b");
        await project.SentAsync("deck.created");
        await project.SentAsync("deck.created", daysAgo: 30);
        await project.SentAsync("deck.created", daysAgo: 40);
        await project.SentAsync("create_deck", "mcp", person: "c", number: 5);
        await project.SentAsync("create_deck", "mcp", person: "d", number: 7.5);
        await project.SentAsync("create_deck", "mcp", daysAgo: 30, number: 100);
        await project.SentAsync("deck.exported", person: "e");

        var (report, summary) = await ReportAsync(project, new { names = new[] { "deck.created", "create_deck" } });

        Rows(report).ShouldBe(["deck.created web 2 3 2 null", "create_deck mcp 2 2 1 12.5"]);
        report.GetProperty("together").GetRawText().ShouldBe("""{"people":4,"people_share_percent":80,"uses":5,"uses_before":3,"change_percent":67}""");
        report.GetProperty("project").GetString().ShouldBe(project.Key);
        report.GetProperty("app").GetString().ShouldBe(project.AppName);
        report.GetProperty("days").GetInt32().ShouldBe(28);
        report.GetProperty("installation").ValueKind.ShouldBe(JsonValueKind.Null);
        report.GetProperty("active_people").GetInt32().ShouldBe(5);
        report.GetProperty("by_tag").ValueKind.ShouldBe(JsonValueKind.Null);
        report.GetProperty("open_url").GetString()!.ShouldEndWith($"/p/{project.Key}/findings");
        summary.ShouldBe($"deck.created and create_deck in {project.Key}: 5 uses in 28 days, 3 in the 28 before (+67%), by 4 of 5 active people.");
    }

    [Test]
    public async Task FindingsReport_WhenOnePersonUsedBoth_ShouldCountThemOnce()
    {
        var project = await ProjectAsync();
        await project.SentAsync("deck.created", person: "a");
        await project.SentAsync("create_deck", "mcp", person: "a");
        await project.SentAsync("deck.created", person: "b");
        await project.SentAsync("deck.exported", person: "c");

        var (report, _) = await ReportAsync(project, new { names = new[] { "deck.created", "create_deck" } });

        Rows(report).ShouldBe(["deck.created web 2 2 0 null", "create_deck mcp 1 1 0 null"]);
        var together = report.GetProperty("together");
        together.GetProperty("people").GetInt32().ShouldBe(2);
        together.GetProperty("people_share_percent").GetInt32().ShouldBe(67);
    }

    [Test]
    public async Task FindingsReport_WhenByTag_ShouldSplitByValueAndShowEventsWithoutIt()
    {
        var project = await ProjectAsync();
        await project.SentAsync("deck.exported", person: "a", tags: """{"variant":"A"}""");
        await project.SentAsync("deck.exported", person: "a", tags: """{"variant":"A"}""");
        await project.SentAsync("deck.exported", person: "b", tags: """{"variant":"B"}""");
        await project.SentAsync("deck.exported", person: "c", tags: """{"variant":"B"}""");
        await project.SentAsync("deck.exported", person: "c", tags: """{"variant":"B"}""");
        await project.SentAsync("deck.exported", daysAgo: 30, tags: """{"variant":"B"}""");
        await project.SentAsync("deck.exported", daysAgo: 30, tags: """{"variant":"C"}""");
        await project.SentAsync("deck.exported", tags: """{"format":"pdf"}""");
        await project.SentAsync("deck.created", tags: """{"variant":"A"}""");

        var (report, _) = await ReportAsync(project, new { names = new[] { "deck.exported" }, by_tag = "variant" });

        report.GetProperty("by_tag").GetRawText().ShouldBe(
            """[{"value":"B","people":2,"uses":3,"uses_before":1},{"value":"A","people":1,"uses":2,"uses_before":0},{"value":"C","people":null,"uses":0,"uses_before":1},{"value":null,"people":null,"uses":1,"uses_before":0}]""");
    }

    [Test]
    public async Task FindingsReport_WhenATagHasMoreThanTwentyValues_ShouldKeepTheTwentyMostUsedAndThoseWithoutIt()
    {
        var project = await ProjectAsync();
        for (var i = 10; i < 31; i++)
        {
            await project.SentAsync("deck.exported", tags: $$"""{"variant":"v{{i}}"}""");
        }

        await project.SentAsync("deck.exported", tags: """{"variant":"v30"}""");
        await project.SentAsync("deck.exported");

        var (report, _) = await ReportAsync(project, new { names = new[] { "deck.exported" }, by_tag = "variant" });

        var values = report.GetProperty("by_tag").EnumerateArray().Select(row => row.GetProperty("value").GetString()).ToList();
        values.ShouldBe(["v30", .. Enumerable.Range(10, 19).Select(i => $"v{i}"), null]);
    }

    [Test]
    public async Task FindingsReport_WhenByTagHasNoNames_ShouldRefuseOnByTag()
    {
        var project = await ProjectAsync();

        var refusal = await RefusalAsync(project, new { by_tag = "variant" });

        refusal.ShouldBe((ApiErrorCodes.Validation, "by_tag"));
    }

    [TestCase("")]
    [TestCase("a-tag-name-of-forty-one-characters-------")]
    public async Task FindingsReport_WhenTheTagNameIsNotOneToForty_ShouldRefuseOnByTag(string tag)
    {
        var project = await ProjectAsync();
        var longest = await AskAsync(project, new { names = new[] { "deck.created" }, by_tag = new string('t', 40) });
        longest.IsToolError().ShouldBeFalse();

        var refusal = await RefusalAsync(project, new { names = new[] { "deck.created" }, by_tag = tag });

        refusal.ShouldBe((ApiErrorCodes.Validation, "by_tag"));
    }

    [Test]
    public async Task FindingsReport_WhenThereAreNotOneToTwentyNames_ShouldRefuseOnNames()
    {
        var project = await ProjectAsync();
        var twenty = await AskAsync(project, new { names = Enumerable.Repeat("deck.created", 20) });
        twenty.IsToolError().ShouldBeFalse();

        var tooMany = await RefusalAsync(project, new { names = Enumerable.Repeat("deck.created", 21) });
        var none = await RefusalAsync(project, new { names = Array.Empty<string>() });
        var blank = await RefusalAsync(project, new { names = new[] { " " } });

        new[] { tooMany, none, blank }.ShouldBe(Enumerable.Repeat<(string?, string?)>((ApiErrorCodes.Validation, "names"), 3));
    }

    [Test]
    public async Task FindingsReport_WhenANameWasNeverSent_ShouldSayZero()
    {
        var project = await ProjectAsync();
        await project.SentAsync("deck.created", daysAgo: 100, person: "a", number: 1);

        var (report, summary) = await ReportAsync(project, new { names = new[] { "never.sent", "deck.created", "never.sent" } });

        Rows(report).ShouldBe(["deck.created web null 0 0 null", "never.sent null null 0 0 null"]);
        report.GetProperty("active_people").ValueKind.ShouldBe(JsonValueKind.Null);
        report.GetProperty("together").GetRawText().ShouldBe("""{"people":null,"people_share_percent":null,"uses":0,"uses_before":0,"change_percent":null}""");
        summary.ShouldBe($"never.sent and deck.created in {project.Key}: 0 uses in 28 days, 0 in the 28 before.");
    }

    [Test]
    public async Task FindingsReport_WhenAnInstallationIsNamed_ShouldCountOnlyThatOne()
    {
        var project = await ProjectAsync();
        await project.SentAsync("deck.created", person: "a", installation: "notes.example.com:8443", tags: """{"variant":"A"}""", number: 2);
        await project.SentAsync("deck.created", daysAgo: 30, installation: "notes.example.com:8443");
        await project.SentAsync("deck.created", person: "b", tags: """{"variant":"B"}""", number: 3);
        await project.SentAsync("deck.created", daysAgo: 30);

        var (report, summary) = await ReportAsync(
            project, new { names = new[] { "deck.created" }, installation = "Notes.Example.com:8443", by_tag = "variant" });

        Rows(report).ShouldBe(["deck.created web 1 1 1 2"]);
        report.GetProperty("installation").GetString().ShouldBe("notes.example.com:8443");
        report.GetProperty("active_people").GetInt32().ShouldBe(1);
        report.GetProperty("together").GetProperty("uses").GetInt32().ShouldBe(1);
        report.GetProperty("by_tag").EnumerateArray().Select(row => row.GetProperty("value").GetString()).ShouldBe(["A", null]);
        summary.ShouldStartWith($"deck.created in {project.Key} on notes.example.com:8443: 1 use in 28 days");
    }

    [Test]
    public async Task FindingsReport_WhenTheInstallationHasSentNothing_ShouldRefuseOnInstallation()
    {
        var project = await ProjectAsync();
        var other = await ProjectAsync();
        await project.SentAsync("deck.created");
        await other.SentAsync("deck.created", installation: "other.example.com");

        var refusal = await RefusalAsync(project, new { installation = "other.example.com" });

        refusal.ShouldBe((ApiErrorCodes.Validation, "installation"));
    }

    [TestCase("notes.example.com:443")]
    [TestCase("Notes.Example.com:80")]
    public async Task FindingsReport_WhenTheInstallationHasADefaultPort_ShouldCountTheOneWithoutIt(string installation)
    {
        var project = await ProjectAsync();
        await project.SentAsync("deck.created", installation: "notes.example.com");

        var (report, _) = await ReportAsync(project, new { installation });

        report.GetProperty("installation").GetString().ShouldBe("notes.example.com");
        Rows(report).Length.ShouldBe(1);
    }

    [Test]
    public async Task FindingsReport_WhenTheInstallationHoldsANul_ShouldRefuseOnInstallation()
    {
        var project = await ProjectAsync();

        var refusal = await RefusalAsync(project, new { installation = "notes\0.example.com" });

        refusal.ShouldBe((ApiErrorCodes.Validation, "installation"));
    }

    // The report waits for the lock on finding_name after it has begun to read; the event stored meanwhile is in none of its numbers.
    [Test]
    public async Task FindingsReport_WhenAnEventArrivesWhileItIsRead_ShouldLeaveItOutOfEveryNumber()
    {
        var project = await ProjectAsync();
        await project.SentAsync("deck.created");
        await using var writer = await OpenDatabaseAsync();
        await using var transaction = await writer.BeginTransactionAsync();
        await writer.ExecuteAsync("LOCK TABLE finding_name IN ACCESS EXCLUSIVE MODE");
        var asked = ReportAsync(project, new { names = new[] { "deck.created" } });
        await UntilWaitingForFindingNameAsync(asked);
        await project.On(writer).SentAsync("deck.created", person: "a");
        await transaction.CommitAsync();

        var (report, summary) = await asked;

        Rows(report).ShouldBe(["deck.created web null 1 0 null"]);
        report.GetProperty("active_people").ValueKind.ShouldBe(JsonValueKind.Null);
        report.GetProperty("together").GetRawText().ShouldBe("""{"people":null,"people_share_percent":null,"uses":1,"uses_before":0,"change_percent":null}""");
        summary.ShouldBe($"deck.created in {project.Key}: 1 use in 28 days, 0 in the 28 before.");
    }

    private async Task UntilWaitingForFindingNameAsync(Task asked)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var waiting = new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM pg_locks l JOIN pg_database d ON d.oid = l.database WHERE d.datname = current_database() AND l.relation = 'finding_name'::regclass AND NOT l.granted)",
            cancellationToken: limit.Token);
        while (!await _connection.ExecuteScalarAsync<bool>(waiting))
        {
            asked.IsCompleted.ShouldBeFalse("The report answered without waiting for the lock.");
        }
    }

    [TestCase(181)]
    [TestCase(0)]
    public async Task FindingsReport_WhenDaysIsOver180_ShouldRefuseOnDays(int days)
    {
        var project = await ProjectAsync();
        var longest = await AskAsync(project, new { days = 180 });
        longest.IsToolError().ShouldBeFalse();

        var refusal = await RefusalAsync(project, new { days });

        refusal.ShouldBe((ApiErrorCodes.Validation, "days"));
    }

    [Test]
    public async Task FindingsReport_WhenDaysIsGiven_ShouldCompareTwoPeriodsOfThatLength()
    {
        var project = await ProjectAsync();
        await project.SentAsync("deck.created", daysAgo: 0);
        await project.SentAsync("deck.created", daysAgo: 7);
        await project.SentAsync("deck.created", daysAgo: 7.001);
        await project.SentAsync("deck.created", daysAgo: 14);
        await project.SentAsync("deck.created", daysAgo: 14);
        await project.SentAsync("deck.created", daysAgo: 14);
        await project.SentAsync("deck.created", daysAgo: 14.001);

        var (report, summary) = await ReportAsync(project, new { days = 7, names = new[] { "deck.created" } });

        Rows(report).ShouldBe(["deck.created web null 2 4 null"]);
        summary.ShouldBe($"deck.created in {project.Key}: 2 uses in 7 days, 4 in the 7 before (\u221250%).");
    }

    [Test]
    public async Task FindingsReport_WhenThePeriodIsOneDay_ShouldSayDayWithoutANumber()
    {
        var project = await ProjectAsync();
        await project.SentAsync("deck.created", daysAgo: 0.5);

        var (_, listed) = await ReportAsync(project, new { days = 1, names = new[] { "deck.created" } });
        var (_, all) = await ReportAsync(project, new { days = 1 });

        listed.ShouldBe($"deck.created in {project.Key}: 1 use in the last day, 0 in the day before.");
        all.ShouldBe($"1 name in {project.Key} in the last day.");
    }

    [Test]
    public async Task FindingsReport_WhenTheEarlierPeriodHasNone_ShouldLeaveOutTheChange()
    {
        var project = await ProjectAsync();
        await project.SentAsync("deck.created", person: "a");

        var (report, summary) = await ReportAsync(project, new { names = new[] { "deck.created" } });

        report.GetProperty("together").GetProperty("change_percent").ValueKind.ShouldBe(JsonValueKind.Null);
        summary.ShouldBe($"deck.created in {project.Key}: 1 use in 28 days, 0 in the 28 before, by 1 of 1 active person.");
    }

    [Test]
    public async Task FindingsReport_WhenNoNamesAreListed_ShouldListTheMostUsedWithoutAddingThemUp()
    {
        var project = await ProjectAsync();
        await project.SentAsync("open_poll", "mcp", person: "a");
        await project.SentAsync("open_poll", person: "b");
        await project.SentAsync("b.twice");
        await project.SentAsync("b.twice");
        await project.SentAsync("a.once");
        await project.SentAsync("gone", daysAgo: 30);
        await project.SentAsync("too.old", daysAgo: 60);

        var (report, summary) = await ReportAsync(project);

        Rows(report).ShouldBe(
            ["b.twice web null 2 0 null", "a.once web null 1 0 null", "open_poll mcp 1 1 0 null", "open_poll web 1 1 0 null", "gone web null 0 1 null"]);
        report.GetProperty("together").ValueKind.ShouldBe(JsonValueKind.Null);
        summary.ShouldBe($"3 names in {project.Key} in the last 28 days, 2 active people.");
    }

    [Test]
    public async Task FindingsReport_WhenMoreThanFiftyNamesWereUsed_ShouldListFiftyAndSayThereMayBeMore()
    {
        var project = await ProjectAsync();
        for (var i = 10; i < 61; i++)
        {
            await project.SentAsync($"name.{i}");
        }

        var (report, summary) = await ReportAsync(project);

        report.GetProperty("names").GetArrayLength().ShouldBe(50);
        summary.ShouldBe($"At least 50 names in {project.Key} in the last 28 days.");
    }

    [Test]
    public async Task FindingsReport_WhenTheFiftiethRowWasNotUsedInThePeriod_ShouldCountTheNamesExactly()
    {
        var project = await ProjectAsync();
        for (var i = 10; i < 59; i++)
        {
            await project.SentAsync($"name.{i}");
        }

        await project.SentAsync("gone.a", daysAgo: 30);
        await project.SentAsync("gone.b", daysAgo: 30);

        var (report, summary) = await ReportAsync(project);

        report.GetProperty("names").GetArrayLength().ShouldBe(50);
        summary.ShouldBe($"49 names in {project.Key} in the last 28 days.");
    }

    // Anyone may send the largest number there is, and two of them overflow a plain sum.
    [Test]
    public async Task FindingsReport_WhenTheNumbersAreHuge_ShouldStillAnswer()
    {
        var project = await ProjectAsync();
        await project.SentAsync("deck.created", number: double.MaxValue);
        await project.SentAsync("deck.created", number: double.MaxValue);

        var (report, _) = await ReportAsync(project);

        report.GetProperty("names")[0].GetProperty("number_total").GetDouble().ShouldBe(2e300);
    }
}
