using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Contracts.Findings;
using ShipLean.TestSupport;

namespace ShipLean.WebApi.Tests.Findings.Intake;

// What a stored batch looks like in the tables of K3.
[TestFixture]
public class IntakeRowTests : IntakeFixture
{
    private const string ChromeOnMac =
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/142.0.0.0 Safari/537.36";

    private sealed record Row(
        long Id, DateTime At, DateTime ReceivedAt, string Source, string Installation, string Name, double? Number, string? Outcome,
        int? DurationMs, byte[]? Person, string? Agent, string? Browser, string? Os, string? Device, string? Language, string Tags, string Library);

    private async Task<Row> ReadRowAsync(Guid projectId)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<Row>(
            """
            SELECT id AS Id, at AS At, received_at AS ReceivedAt, source AS Source, installation AS Installation, name AS Name,
                   number AS Number, outcome AS Outcome, duration_ms AS DurationMs, person AS Person, agent AS Agent, browser AS Browser,
                   os AS Os, device AS Device, language AS Language, tags::text AS Tags, library AS Library
            FROM finding WHERE project_id = @projectId
            """,
            new { projectId });
    }

    private static async Task<FindingsBatchDto> SampleAsync(string file)
        => JsonSerializer.Deserialize<FindingsBatchDto>(
            await File.ReadAllTextAsync(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "findings", file)),
            JsonSerializerOptions.Web)!;

    private async Task<byte[]> HashAsync(Guid projectId, string installation, string person)
    {
        await using var connection = await OpenDatabaseAsync();
        var salt = await connection.ExecuteScalarAsync<string>("SELECT findings_salt::text FROM project WHERE id = @projectId", new { projectId });
        return SHA256.HashData(Encoding.UTF8.GetBytes($"{salt}\n{installation}\n{person}"));
    }

    [Test]
    public async Task Intake_WhenABrowserBatchArrives_ShouldStoreTheRowOfTheSample()
    {
        var (project, _) = await ArrangeAsync("SlideWorks");

        var result = await StoreAsync(
            await SampleAsync("batch-js.json"), new FindingsSender("https://Notes.Example.com:443", ChromeOnMac, "en-au,en;q=0.9"));

        result.ShouldBe(FindingsIntakeResult.Stored);
        var row = await ReadRowAsync(project);
        row.Id.ShouldBeGreaterThan(0);
        row.ReceivedAt.ShouldBe(Clock.GetUtcNow().UtcDateTime);
        row.At.ShouldBe(row.ReceivedAt.AddMilliseconds(-3100));
        row.Source.ShouldBe("web");
        row.Installation.ShouldBe("notes.example.com");
        row.Name.ShouldBe("deck.exported");
        row.Number.ShouldBe(12);
        row.Outcome.ShouldBeNull();
        row.DurationMs.ShouldBeNull();
        row.Person.ShouldBe(await HashAsync(project, "notes.example.com", "7b1e0f52-0c7e-4a0e-9d5f-3f1c2a6b8d10"));
        row.Agent.ShouldBeNull();
        row.Browser.ShouldBe("Chrome");
        row.Os.ShouldBe("macOS");
        row.Device.ShouldBe("desktop");
        row.Language.ShouldBe("en-AU");
        JsonSerializer.Deserialize<Dictionary<string, string>>(row.Tags).ShouldBe(
            new Dictionary<string, string> { ["format"] = "pdf", ["variant"] = "B" }, ignoreOrder: true);
        row.Library.ShouldBe("js/0.1.0");
        (await CountAsync("finding_name", project)).ShouldBe(1);
        (await CountAsync("finding_installation", project)).ShouldBe(1);
    }

    [Test]
    public async Task Intake_WhenAnMcpBatchArrives_ShouldStoreToolOutcomeTimeAndAgent()
    {
        var (project, _) = await ArrangeAsync("ScribeWorks");

        // The headers are the .NET library's own, so none of them describes a person's browser.
        var result = await StoreAsync(await SampleAsync("batch-mcp.json"), new FindingsSender("null", ChromeOnMac, "en-AU"));

        result.ShouldBe(FindingsIntakeResult.Stored);
        var row = await ReadRowAsync(project);
        row.Source.ShouldBe("mcp");
        row.Name.ShouldBe("create_note");
        row.Installation.ShouldBe("notes.example.com");
        row.Number.ShouldBe(3);
        row.Outcome.ShouldBe("ok");
        row.DurationMs.ShouldBe(412);
        row.Agent.ShouldBe("Claude Code");
        row.Person.ShouldBe(await HashAsync(project, "notes.example.com", "5d0c9c1e-6a3b-4c55-8f0e-2b7f7f3f9a21"));
        (row.Browser, row.Os, row.Device, row.Language).ShouldBe((null, null, null, null));
        row.Tags.ShouldBe("""{"template": "q3"}""");
        row.Library.ShouldBe("mcp-dotnet/0.1.0");
    }

    [Test]
    public async Task Intake_WhenThePersonAndInstallationAreTheSameOnBothSides_ShouldStoreOneHash()
    {
        var (project, app) = await ArrangeAsync();

        await StoreAsync(Web(app, Event()) with { Person = "u-42" }, new FindingsSender("https://Notes.Example.com", null, null));
        await StoreAsync(Mcp(app, Event("create_note", "NOTES.example.com:443") with { Person = "u-42" }));

        await using var connection = await OpenDatabaseAsync();
        var hashes = (await connection.QueryAsync<byte[]>("SELECT person FROM finding WHERE project_id = @project", new { project })).ToList();
        hashes.Count.ShouldBe(2);
        hashes[0].ShouldBe(await HashAsync(project, "notes.example.com", "u-42"));
        hashes[1].ShouldBe(hashes[0]);
    }

    [Test]
    public async Task Intake_WhenStored_ShouldNotContainThePersonsIdAnywhereInTheRow()
    {
        var (project, app) = await ArrangeAsync();
        const string person = "person-4711-secret";

        await StoreAsync(Web(app, Event()) with { Person = person }, new FindingsSender(Origin, ChromeOnMac, "en-AU;q=0.8,secret-tail"));
        await StoreAsync(Mcp(app, Event("create_note", "notes.example.com") with
        {
            Person = person,
            Agent = new FindingsEventAgentDto(null, null, "helper/1.0 (host 203.0.113.9)"),
        }));

        await using var connection = await OpenDatabaseAsync();
        var rows = string.Concat(await connection.QueryAsync<string>(
            """
            SELECT row_to_json(f)::text FROM finding f WHERE project_id = @project
            UNION ALL SELECT row_to_json(n)::text FROM finding_name n WHERE project_id = @project
            UNION ALL SELECT row_to_json(i)::text FROM finding_installation i WHERE project_id = @project
            """,
            new { project }));
        rows.ShouldContain("note.created");
        rows.ShouldContain("helper");
        rows.ShouldNotContain(person);
        rows.ShouldNotContain(Convert.ToHexStringLower(Encoding.UTF8.GetBytes(person)));
        rows.ShouldNotContain("Mozilla");
        rows.ShouldNotContain("203.0.113.9");
        rows.ShouldNotContain("secret-tail");
    }

    [TestCase(null)]
    [TestCase("")]
    public async Task Intake_WhenThereIsNoPerson_ShouldStoreNone(string? person)
    {
        var (project, app) = await ArrangeAsync();

        await StoreAsync(Web(app, Event()) with { Person = person });

        (await ReadRowAsync(project)).Person.ShouldBeNull();
    }

    [TestCase(-86_400_000, 3000, 3000)]
    [TestCase(86_400_000, 3000, 3000)]
    [TestCase(0, -5000, 0)]
    [TestCase(0, 3_456_000_000, 2_592_000_000)]
    public async Task Intake_WhenTheSendersClockIsADayWrong_ShouldUseTheServersTime(long wrongBy, long age, long storedAge)
    {
        var (project, app) = await ArrangeAsync();

        await StoreAsync(Web(app, Event() with { At = Sent + wrongBy - age }) with { Sent = Sent + wrongBy });

        var row = await ReadRowAsync(project);
        row.ReceivedAt.ShouldBe(Clock.GetUtcNow().UtcDateTime);
        row.At.ShouldBe(row.ReceivedAt.AddMilliseconds(-storedAge));
    }

    [Test]
    public async Task Intake_WhenAnEventCanNotBeInserted_ShouldStoreNothingOfTheBatch()
    {
        var (project, app) = await ArrangeAsync();
        var batch = Web(app, Event("goes.in"), Event("cannot.go.in"));
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("ALTER TABLE finding ADD CONSTRAINT refuse_one CHECK (name <> 'cannot.go.in')");

        var failure = await Should.ThrowAsync<PostgresException>(() => StoreAsync(batch));

        failure.ConstraintName.ShouldBe("refuse_one");
        (await CountAsync("finding", project)).ShouldBe(0);
        (await CountAsync("finding_name", project)).ShouldBe(0);
        (await CountAsync("finding_installation", project)).ShouldBe(0);
        await connection.ExecuteAsync("ALTER TABLE finding DROP CONSTRAINT refuse_one");
        await StoreAsync(batch);
        (await CountAsync("finding", project)).ShouldBe(2);
        (await CountAsync("finding_name", project)).ShouldBe(2);
        (await CountAsync("finding_installation", project)).ShouldBe(1);
    }

    [Test]
    public async Task Intake_WhenTagsAndTheAgentAreOfEveryKind_ShouldStoreThemAsText()
    {
        var (project, app) = await ArrangeAsync();

        await StoreAsync(Mcp(app, Event("create_note", "notes.example.com") with
        {
            Tags = Tags("""{"text":"a","number":1.50,"yes":true,"no":false}"""),
        }));

        var row = await ReadRowAsync(project);
        JsonSerializer.Deserialize<Dictionary<string, string>>(row.Tags).ShouldBe(
            new Dictionary<string, string> { ["text"] = "a", ["number"] = "1.50", ["yes"] = "true", ["no"] = "false" }, ignoreOrder: true);
        row.Agent.ShouldBe("Unknown");
        (row.Outcome, row.DurationMs, row.Person).ShouldBe((null, null, null));
    }
}
