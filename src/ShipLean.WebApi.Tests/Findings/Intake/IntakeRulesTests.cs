using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Findings;

namespace ShipLean.WebApi.Tests.Findings.Intake;

// The rules of K1, each broken once: a validation error that names the field, and nothing stored.
[TestFixture]
public class IntakeRulesTests : IntakeFixture
{
    private Guid _project;
    private string _app = null!;

    [OneTimeSetUp]
    public async Task ArrangeProjectAsync() => (_project, _app) = await ArrangeAsync();

    private static TestCaseData Broken(
        string name, string field, Func<FindingsBatchDto, FindingsBatchDto> breaks, bool mcp = false, string? origin = Origin)
        => new TestCaseData(breaks, field, mcp, origin).SetArgDisplayNames(name);

    private static TestCaseData BrokenEvent(
        string name, string field, Func<FindingsEventDto, FindingsEventDto> breaks, bool mcp = false)
        => Broken(name, field, batch => batch with { Events = [batch.Events![0], breaks(batch.Events[0]!)] }, mcp);

    private static TestCaseData BrokenTags(string name, string json) => BrokenEvent(name, "tags", e => e with { Tags = Tags(json) });

    private static IEnumerable<TestCaseData> BrokenRules()
    {
        const string lone = "a\ud800";
        const string nul = "a\0b";
        var events = Enumerable.Repeat(Event(), 101).ToArray();
        var elevenTags = "{" + string.Join(",", Enumerable.Range(0, 11).Select(i => $"\"t{i}\":1")) + "}";

        yield return Broken("no app", "app", b => b with { App = null });
        yield return Broken("blank app", "app", b => b with { App = "  " });
        yield return Broken("app of 61", "app", b => b with { App = new string('a', 61) });
        yield return Broken("app with U+0000", "app", b => b with { App = nul });
        yield return Broken("app with a lone surrogate", "app", b => b with { App = lone });
        yield return Broken("no library", "library", b => b with { Library = null });
        yield return Broken("library of 41", "library", b => b with { Library = "js/" + new string('1', 38) });
        yield return Broken("another library", "library", b => b with { Library = "ruby/1.0" });
        yield return Broken("library with U+0000", "library", b => b with { Library = "js/\0" });
        yield return Broken("no sent", "sent", b => b with { Sent = null });
        yield return Broken("sent below 0", "sent", b => b with { Sent = -1 });
        yield return Broken("sent after 9999", "sent", b => b with { Sent = 253402300800000 });
        yield return Broken("no events", "events", b => b with { Events = null });
        yield return Broken("empty events", "events", b => b with { Events = [] });
        yield return Broken("101 events", "events", b => b with { Events = events });
        yield return Broken("a null event", "events", b => b with { Events = [b.Events![0], null] });
        yield return Broken("no Origin", "origin", b => b, origin: null);
        yield return Broken("a null Origin", "origin", b => b, origin: "null");
        yield return Broken("an Origin with a path", "origin", b => b, origin: Origin + "/page");
        yield return Broken("an Origin with a user", "origin", b => b, origin: "https://me@notes.example.com");
        yield return Broken("person of 201", "person", b => b with { Person = new string('p', 201) });
        yield return Broken("person with U+0000", "person", b => b with { Person = nul });
        yield return Broken("person with a lone surrogate", "person", b => b with { Person = lone });
        yield return BrokenEvent("no name", "name", e => e with { Name = null });
        yield return BrokenEvent("name with a space", "name", e => e with { Name = "note created" });
        yield return BrokenEvent("name starting with a dot", "name", e => e with { Name = ".note" });
        yield return BrokenEvent("name of 101", "name", e => e with { Name = new string('n', 101) });
        yield return BrokenEvent("name ending in a line break", "name", e => e with { Name = "note\n" });
        yield return BrokenEvent("no at", "at", e => e with { At = null });
        yield return BrokenEvent("at below 0", "at", e => e with { At = -1 });
        yield return BrokenEvent("at after 9999", "at", e => e with { At = 253402300800000 });
        yield return BrokenEvent("infinite number", "number", e => e with { Number = double.PositiveInfinity });
        yield return BrokenEvent("NaN number", "number", e => e with { Number = double.NaN });
        yield return BrokenTags("11 tags", elevenTags);
        yield return BrokenTags("an empty tag key", """{"":1}""");
        yield return BrokenTags("a tag key of 41", $$"""{"{{new string('k', 41)}}":1}""");
        yield return BrokenTags("a tag key with U+0000", """{"a\u0000":1}""");
        yield return BrokenTags("a tag of 101", $$"""{"k":"{{new string('v', 101)}}"}""");
        yield return BrokenTags("a tag number of 101 digits", $$"""{"k":{{new string('9', 101)}}}""");
        yield return BrokenTags("an infinite tag number", """{"k":1e999}""");
        yield return BrokenTags("a null tag", """{"k":null}""");
        yield return BrokenTags("an object tag", """{"k":{}}""");
        yield return BrokenTags("an array tag", """{"k":[]}""");
        yield return BrokenTags("a tag with U+0000", """{"k":"a\u0000"}""");
        yield return BrokenTags("a tag with a lone surrogate", """{"k":"a\ud800"}""");
        yield return BrokenEvent("no installation", "installation", e => e with { Installation = null }, mcp: true);
        yield return BrokenEvent("installation with a space", "installation", e => e with { Installation = "no host" }, mcp: true);
        yield return BrokenEvent("installation of 256", "installation", e => e with { Installation = new string('h', 256) }, mcp: true);
        yield return BrokenEvent("installation with U+0000", "installation", e => e with { Installation = nul }, mcp: true);
        yield return BrokenEvent("mcp person of 201", "person", e => e with { Person = new string('p', 201) }, mcp: true);
        yield return BrokenEvent("another outcome", "outcome", e => e with { Outcome = "maybe" }, mcp: true);
        yield return BrokenEvent("duration below 0", "durationMs", e => e with { DurationMs = -1 }, mcp: true);
        yield return BrokenEvent("clientInfo with U+0000", "agent", e => e with { Agent = new(nul, null, null) }, mcp: true);
        yield return BrokenEvent("originator with a lone surrogate", "agent", e => e with { Agent = new(null, lone, null) }, mcp: true);
        yield return BrokenEvent("userAgent with U+0000", "agent", e => e with { Agent = new("cursor", null, nul) }, mcp: true);
    }

    [TestCaseSource(nameof(BrokenRules))]
    public async Task Intake_WhenOneEventBreaksARule_ShouldStoreNothing(
        Func<FindingsBatchDto, FindingsBatchDto> breaks, string field, bool mcp, string? origin)
    {
        var good = mcp ? Mcp(_app, Event("create_note", "notes.example.com")) : Web(_app, Event());
        (await StoreAsync(good)).ShouldBe(FindingsIntakeResult.Stored);
        var before = await CountAsync("finding", _project);
        var broken = breaks(good with { Events = [good.Events![0]! with { Name = "never.stored" }] });

        var refused = await Should.ThrowAsync<ApiException>(() => StoreAsync(broken, new FindingsSender(origin, null, null)));

        refused.Code.ShouldBe(ApiErrorCodes.Validation);
        refused.Field.ShouldBe(field);
        before.ShouldBeGreaterThan(0);
        (await CountAsync("finding", _project)).ShouldBe(before);
        (await CountAsync("finding_name", _project)).ShouldBeLessThanOrEqualTo(2);
    }

    [Test]
    public async Task Intake_WhenARuleIsBroken_ShouldNotRepeatWhatWasSent()
    {
        var sent = "id-4711-" + new string('p', 201);

        var refused = await Should.ThrowAsync<ApiException>(() => StoreAsync(Web(_app, Event()) with { Person = sent }));

        refused.Message.ShouldNotContain("4711");
    }

    [Test]
    public async Task Intake_WhenEveryValueIsAtItsLimit_ShouldStoreIt()
    {
        var (project, app) = await ArrangeAsync(new string('L', 60));
        var ten = "{" + string.Join(",", Enumerable.Range(0, 10).Select(i => $"\"{i}{new string('k', 39)}\":\"{new string('v', 100)}\"")) + "}";
        var full = Event(new string('n', 100)) with { Number = double.MaxValue, Tags = Tags(ten), At = 0 };
        var batch = Web($" {app.ToLowerInvariant()} ", [.. Enumerable.Repeat(full, 100)]) with
        {
            Library = "js/" + new string('1', 37), Person = new string('p', 200), Sent = 253402300799999,
        };

        (await StoreAsync(batch)).ShouldBe(FindingsIntakeResult.Stored);

        (await CountAsync("finding", project)).ShouldBe(100);
    }

    [TestCase("nobody's app")]
    [TestCase("' OR 1=1 --")]
    public async Task Intake_WhenTheAppMatchesNoProjectWithFindingsOn_ShouldAnswerUnknownApp(string app)
    {
        var result = await StoreAsync(Web(app, Event()));

        result.ShouldBe(FindingsIntakeResult.UnknownApp);
    }

    [Test]
    public async Task Intake_WhenTheProjectHasFindingsOff_ShouldAnswerUnknownApp()
    {
        var (project, app) = await ArrangeAsync(enabled: false);

        var result = await StoreAsync(Web(app, Event()));

        result.ShouldBe(FindingsIntakeResult.UnknownApp);
        (await CountAsync("finding", project)).ShouldBe(0);
    }
}
