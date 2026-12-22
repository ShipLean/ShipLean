using Microsoft.Extensions.Time.Testing;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.TestSupport.Cursor;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor;

[TestFixture]
public class FakeCursorApiTests
{
    private static readonly CursorCall Call = new("https://api.cursor.com", "key-1");

    [Test]
    public async Task MintSubTokenAsync_WhenScripted_ShouldAnswerTheScriptAndRecordTheCall()
    {
        var fake = new FakeCursorApi();
        var expires = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        fake.Script(nameof(ICursorAgentsApi.MintSubTokenAsync), new CursorSubToken("scripted", expires));

        var token = await fake.MintSubTokenAsync(Call, "ana@example.com");

        token.ShouldBe(new CursorSubToken("scripted", expires));
        fake.Calls.Count.ShouldBe(1);
        fake.Calls[0].Method.ShouldBe(nameof(ICursorAgentsApi.MintSubTokenAsync));
        fake.Calls[0].Call.ShouldBe(Call);
        fake.Calls[0].Arguments.ShouldBe(["ana@example.com"]);
    }

    [Test]
    public async Task CreateAgentAsync_WhenNothingScripted_ShouldAnswerTheContractShapeForTheRequestedAgent()
    {
        var fake = new FakeCursorApi();
        var create = new CursorAgentCreate("bc-1", "Do it", null, null, [new CursorRepo("https://git/r", "main")], [], true);

        var created = await fake.CreateAgentAsync(Call, create);

        created.AgentId.ShouldBe("bc-1");
        created.RunId.ShouldNotBeNullOrEmpty();
        fake.CallsTo(nameof(ICursorAgentsApi.CreateAgentAsync)).Single().Arguments.Single().ShouldBe(create);
    }

    [Test]
    public async Task CreateAgentAsync_WhenScriptedWithRefusalThenAnswer_ShouldThrowOnceThenRepeatTheLastAnswer()
    {
        var fake = new FakeCursorApi();
        var created = new CursorAgentCreated("bc-1", "run-9", null);
        fake.Script(nameof(ICursorAgentsApi.CreateAgentAsync), new CursorApiException(409, "exists", CursorRefusalKind.Duplicate), created);
        var create = new CursorAgentCreate("bc-1", "Do it", null, null, [], [], false);

        var refused = await Should.ThrowAsync<CursorApiException>(() => fake.CreateAgentAsync(Call, create));
        var first = await fake.CreateAgentAsync(Call, create);
        var second = await fake.CreateAgentAsync(Call, create);

        refused.Kind.ShouldBe(CursorRefusalKind.Duplicate);
        first.ShouldBe(created);
        second.ShouldBe(created);
        fake.Calls.Count.ShouldBe(3);
    }

    [Test]
    public async Task StreamRunAsync_WhenScripted_ShouldYieldTheScriptedEventsInOrder()
    {
        var fake = new FakeCursorApi();
        IReadOnlyList<CursorRunEvent> scripted = [new("thought", "hm", null), new("status", null, "FINISHED")];
        fake.ScriptStream(scripted);

        var seen = new List<CursorRunEvent>();
        await foreach (var runEvent in fake.StreamRunAsync(Call, "bc-1", "run-1"))
        {
            seen.Add(runEvent);
        }

        seen.ShouldBe(scripted);
        fake.Calls.Single().Arguments.ShouldBe(["bc-1", "run-1"]);
    }

    [Test]
    public async Task EveryMethod_WhenCalled_ShouldRecordItsCallsInOrder()
    {
        var fake = new FakeCursorApi();

        await fake.ArchiveAsync(Call, "bc-1");
        await fake.CancelRunAsync(Call, "bc-1", "run-1");
        await fake.UnarchiveAsync(Call, "bc-1");
        var usage = await fake.GetUsageAsync(Call, "bc-1", "run-1");
        var models = await fake.ListModelsAsync(Call);

        fake.Calls.Select(c => c.Method).ShouldBe(
        [
            nameof(ICursorAgentsApi.ArchiveAsync),
            nameof(ICursorAgentsApi.CancelRunAsync),
            nameof(ICursorAgentsApi.UnarchiveAsync),
            nameof(ICursorAgentsApi.GetUsageAsync),
            nameof(ICursorAgentsApi.ListModelsAsync),
        ]);
        usage.InputTokens.ShouldBeGreaterThan(0);
        models.ShouldNotBeEmpty();
    }

    [Test]
    public async Task StreamRunAsync_WhenScriptedToFailAfterEvents_ShouldYieldThemThenThrow()
    {
        var fake = new FakeCursorApi();
        fake.ScriptStream([new("thought", "a", null), new("action", "b", null)], new CursorApiException(500, "boom", CursorRefusalKind.Transient));
        var seen = new List<string>();

        var failure = await Should.ThrowAsync<CursorApiException>(async () =>
        {
            await foreach (var runEvent in fake.StreamRunAsync(Call, "bc-1", "run-1"))
            {
                seen.Add(runEvent.Kind);
            }
        });

        seen.ShouldBe(["thought", "action"]);
        failure.Status.ShouldBe(500);
    }

    [Test]
    public async Task StreamRunAsync_WhenScriptedToStayOpen_ShouldBlockAfterItsEventsUntilCancelled()
    {
        var fake = new FakeCursorApi();
        fake.ScriptStream([new("thought", "a", null)], thenStayOpen: true);
        using var cancel = new CancellationTokenSource();
        var seen = new List<string>();

        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await foreach (var runEvent in fake.StreamRunAsync(Call, "bc-1", "run-1", cancel.Token))
            {
                seen.Add(runEvent.Kind);
                await cancel.CancelAsync();
            }
        });

        seen.ShouldBe(["thought"]);
    }

    [Test]
    public async Task Refuse_WhenGivenAStatus_ShouldThrowWithTheKindTheRealClassifierGives()
    {
        var fake = new FakeCursorApi();
        fake.Refuse(nameof(ICursorAgentsApi.ArchiveAsync), 401, "no");

        var refused = await Should.ThrowAsync<CursorApiException>(() => fake.ArchiveAsync(Call, "bc-1"));

        refused.Status.ShouldBe(401);
        refused.Body.ShouldBe("no");
        refused.Kind.ShouldBe(CursorRefusalKind.Auth);
    }

    [Test]
    public async Task MintSubTokenAsync_WhenNothingScripted_ShouldExpireAnHourAfterTheClock()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000));
        var fake = new FakeCursorApi(clock: clock);

        var token = await fake.MintSubTokenAsync(Call, "ana@example.com");

        token.ExpiresAt.ShouldBe(clock.GetUtcNow().AddHours(1));
    }

    [Test]
    public void CursorSubToken_WhenPrinted_ShouldNotShowTheToken()
    {
        var token = new CursorSubToken("secret-token", DateTimeOffset.FromUnixTimeSeconds(1_800_000_000));

        token.ToString().ShouldNotContain("secret-token");
        token.ToString().ShouldContain("ExpiresAt");
    }

    [Test]
    public void CursorCall_WhenPrinted_ShouldNotShowTheBearer()
    {
        Call.ToString().ShouldNotContain("key-1");
        Call.ToString().ShouldContain("api.cursor.com");
    }
}
