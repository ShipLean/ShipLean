using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Contracts.Mcp;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Prompts;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Features.Prompts;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Prompts;

// When a save, Keep mine and Use vN leave a built-in update waiting. This host runs a later release, where the Brief built-in has changed.
// Every test arranges a project of its own with Joel as its admin and Priya as a member.
[TestFixture]
public class PromptWaitingSaveTests : ApiFixture
{
    private const string Newer = "A newer built-in brief.";
    private const string Older = "The built-in of an earlier release.";
    private const string Mine = "Mine on the old base.";

    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };
    private static readonly string NewerHash = PromptHash.Of(Newer);
    private static readonly string NewerRef = PromptVersionRef.OfBuiltIn(NewerHash).ToString();
    private static readonly string OlderRef = PromptVersionRef.OfBuiltIn(PromptHash.Of(Older)).ToString();

    private readonly SettableCurrentAgent _agent = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.RemoveAll<ICurrentAgent>();
        services.AddSingleton<ICurrentAgent>(_agent);
        services.RemoveAll<IBuiltInPrompts>();
        services.AddSingleton<IBuiltInPrompts>(_ => new ChangedBuiltInPrompts(new BuiltInPrompts(), new Dictionary<PromptKey, string> { [PromptKey.Brief] = Newer }));
    };

    [SetUp]
    public void NoAgentByDefault() => _agent.Clear();

    private async Task<Guid> ProjectAsync()
    {
        await using var database = await OpenDatabaseAsync();
        return (await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member))).Id;
    }

    // v1 from the built-in of an earlier release, or from today's.
    private async Task SeedAsync(Guid project, bool behind = true, bool inUse = true, bool kept = false)
    {
        var builder = new PromptVersionBuilder(project, PromptKey.Brief).WithText(Mine).WithBuiltInText(behind ? Older : Newer).WithCreatedBy(SeedIds.Users.Joel);
        builder = inUse ? builder.InUse() : builder;
        builder = kept ? builder.WithKeptBuiltInHash(NewerHash) : builder;
        await builder.InsertAsync(ConnectionString);
    }

    private static string Route(Guid project, string tail) => $"api/projects/{project}/prompts/brief/{tail}";

    private async Task<HttpResponseMessage> PostSaveAsync(Guid project, string text, string? tookInBuiltIn = null, int? fromVersion = null)
        => await Api.PostJsonAsync(Route(project, "versions"), new { text, note = "A change.", source = "editor", tookInBuiltIn, fromVersion });

    private static async Task<PromptSavedDto> SavedOfAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return JsonSerializer.Deserialize<PromptSavedDto>(body, Wire)!;
    }

    private async Task<PromptSavedDto> SavedAsync(Guid project, string text, string? tookInBuiltIn = null, int? fromVersion = null)
    {
        using var response = await PostSaveAsync(project, text, tookInBuiltIn, fromVersion);
        return await SavedOfAsync(response);
    }

    private async Task<PromptSavedDto> UsedAsync(Guid project, int number)
    {
        using var response = await Api.PostJsonAsync(Route(project, $"versions/{number}/use"));
        return await SavedOfAsync(response);
    }

    private async Task<int> WaitingAsync(Guid project)
    {
        using var response = await Api.GetAsync($"api/projects/{project}/prompts/mark");
        return JsonSerializer.Deserialize<PromptMarkDto>(await response.Content.ReadAsStringAsync(), Wire)!.Count;
    }

    private async Task<(int Versions, string? NewestBase, string? Kept)> RowsAsync(Guid project)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<(int, string?, string?)>(
            """
            SELECT
                (SELECT count(*)::int FROM prompt_version WHERE project_id = @project),
                (SELECT base_hash FROM prompt_version WHERE project_id = @project ORDER BY number DESC LIMIT 1),
                (SELECT kept_built_in_hash FROM project_prompt WHERE project_id = @project)
            """,
            new { project });
    }

    private static async Task<ApiException?> RefusalAsync(Func<Task> act)
    {
        try
        {
            await act();
            return null;
        }
        catch (ApiException refused)
        {
            return refused;
        }
    }

    [Test]
    public async Task Save_WhenTicked_ShouldClearTheUpdate()
    {
        var project = await ProjectAsync();
        await SeedAsync(project);
        var before = await WaitingAsync(project);

        var saved = await SavedAsync(project, "Merged by hand.", NewerRef);

        before.ShouldBe(1);
        saved.ShouldBe(new PromptSavedDto(PromptKey.Brief, PromptStatus.Custom, 2));
        (await RowsAsync(project)).NewestBase.ShouldBe(NewerHash);
        (await WaitingAsync(project)).ShouldBe(0);
    }

    [Test]
    public async Task Save_WhenTickedWithNothingChanged_ShouldClearTheUpdate()
    {
        var project = await ProjectAsync();
        await SeedAsync(project);

        var saved = await SavedAsync(project, Mine, NewerRef);

        saved.ShouldBe(new PromptSavedDto(PromptKey.Brief, PromptStatus.Custom, 2));
        (await WaitingAsync(project)).ShouldBe(0);
    }

    [Test]
    public async Task Save_WhenUnticked_ShouldStayWaiting()
    {
        var project = await ProjectAsync();
        await SeedAsync(project);

        var saved = await SavedAsync(project, "Edited.");

        saved.ShouldBe(new PromptSavedDto(PromptKey.Brief, PromptStatus.BuiltInUpdated, 2));
        (await RowsAsync(project)).NewestBase.ShouldBe(PromptHash.Of(Older));
        (await WaitingAsync(project)).ShouldBe(1);
    }

    [Test]
    public async Task Save_WhenTickedAgainstAnOlderBuiltIn_ShouldConflict()
    {
        var project = await ProjectAsync();
        await SeedAsync(project);

        using var response = await PostSaveAsync(project, "Merged by hand.", OlderRef);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ApiClient.ReadApiErrorAsync(response)).Code.ShouldBe(ApiErrorCodes.Conflict);
        (await RowsAsync(project)).Versions.ShouldBe(1);
    }

    // The page keeps the ref it opened with, so it is told to reload; an agent is told to read again.
    [TestCase("v1", "The built-in changed since you opened this prompt. Copy what you need, then reload.")]
    [TestCase(null, "The built-in changed since you read it. Read the prompt again, then retry.")]
    public async Task Save_WhenTickedRefIsStale_ShouldSayWhatTheCallerCanDo(string? basedOn, string message)
    {
        var project = await ProjectAsync();
        await SeedAsync(project);

        using var response = await Api.PostJsonAsync(
            Route(project, "versions"), new { text = "Merged by hand.", note = "A change.", source = "editor", basedOn, tookInBuiltIn = OlderRef });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ApiClient.ReadApiErrorAsync(response)).Error.ShouldBe(message);
    }

    [TestCase("")]
    [TestCase("built-in")]
    [TestCase("v1")]
    [TestCase("built-in@nothex!!")]
    public async Task Save_WhenTickedRefIsMalformed_ShouldBeValidation(string tookInBuiltIn)
    {
        var project = await ProjectAsync();
        await SeedAsync(project);

        using var response = await PostSaveAsync(project, "Merged by hand.", tookInBuiltIn);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ApiClient.ReadApiErrorAsync(response)).Field.ShouldBe("tookInBuiltIn");
        (await RowsAsync(project)).Versions.ShouldBe(1);
    }

    [Test]
    public async Task Save_WhenMemberSendsAMalformedRef_ShouldBeForbidden()
    {
        var project = await ProjectAsync();

        using var response = await Api.ActingAs(TestUser.Priya).PostJsonAsync(
            Route(project, "versions"), new { text = "Theirs.", note = "", source = "editor", tookInBuiltIn = "nonsense", fromVersion = 9 });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Save_WhenFromPausedVersionUnticked_ShouldStayWaiting()
    {
        var project = await ProjectAsync();
        await SeedAsync(project, inUse: false);

        var saved = await SavedAsync(project, "Edited from the paused text.", fromVersion: 1);

        saved.ShouldBe(new PromptSavedDto(PromptKey.Brief, PromptStatus.BuiltInUpdated, 2));
        (await RowsAsync(project)).NewestBase.ShouldBe(PromptHash.Of(Older));
        (await WaitingAsync(project)).ShouldBe(1);
    }

    [TestCase(true, 0)]
    [TestCase(false, 1)]
    public async Task Save_WhenPausedTextUnedited_ShouldFollowTheTick(bool ticked, int waiting)
    {
        var project = await ProjectAsync();
        await SeedAsync(project, inUse: false);

        var saved = await SavedAsync(project, Mine, ticked ? NewerRef : null, fromVersion: 1);

        saved.InUseVersion.ShouldBe(2);
        (await WaitingAsync(project)).ShouldBe(waiting);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Save_WhenFromAnUnknownVersion_ShouldBeNotFound(bool ticked)
    {
        var project = await ProjectAsync();
        await SeedAsync(project, inUse: false);

        using var response = await PostSaveAsync(project, "Edited.", ticked ? NewerRef : null, fromVersion: 9);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RowsAsync(project)).Versions.ShouldBe(1);
    }

    // The version in use is what the text started from, whatever the caller names.
    [TestCase(2)]
    [TestCase(9)]
    public async Task Save_WhenAVersionIsInUse_ShouldIgnoreFromVersion(int fromVersion)
    {
        var project = await ProjectAsync();
        await SeedAsync(project);
        await new PromptVersionBuilder(project, PromptKey.Brief).WithBuiltInText(Newer).InsertAsync(ConnectionString);

        var saved = await SavedAsync(project, "Edited.", fromVersion: fromVersion);

        saved.Status.ShouldBe(PromptStatus.BuiltInUpdated);
        (await RowsAsync(project)).NewestBase.ShouldBe(PromptHash.Of(Older));
    }

    public sealed record Mix(bool InUse, bool Behind, bool Kept, bool Ticked, bool Changed, PromptVersionSource Source);

    private static IEnumerable<Mix> Mixes()
    {
        bool[] either = [false, true];
        PromptVersionSource[] sources = [PromptVersionSource.Editor, PromptVersionSource.Mcp];
        return
            from inUse in either
            from behind in either
            from kept in either
            from ticked in either
            from changed in either
            from source in sources
            select new Mix(inUse, behind, kept, ticked, changed, source);
    }

    // Every mix of the save's inputs: the preview and the save allow the same, and the save records the base, the reply and took_in.
    // Not in use, v1 is the paused version the text came from (FromVersion).
    [Test]
    public async Task Save_WhenAnyMixOfInputs_ShouldAgreeWithThePreview([ValueSource(nameof(Mixes))] Mix mix)
    {
        var (inUse, behind, kept, ticked, changed, source) = mix;
        var project = await ProjectAsync();
        await SeedAsync(project, behind, inUse, kept);
        _agent.ActAs("Claude Code", "claude.ai", verified: true);
        var unchanged = inUse ? Mine : Newer;
        var text = changed ? "Edited." : unchanged;
        var tookIn = ticked ? NewerRef : null;
        var expected = new PromptBase(inUse ? 1 : null, NewerRef);
        using var scope = Host.Services.CreateScope();
        var preview = scope.ServiceProvider.GetRequiredService<IPromptSavePreview>();

        var previewRefusal = await RefusalAsync(() => preview.PreviewAsync(project, PromptKey.Brief, text, "A change.", expected, tookInBuiltIn: tookIn));
        using var response = await Api.PostJsonAsync(Route(project, "versions"), new
        {
            text, note = "A change.", source = PromptKeys.ToWire(source), basedOn = inUse ? "v1" : NewerRef, builtIn = NewerRef, tookInBuiltIn = tookIn, fromVersion = inUse ? (int?)null : 1,
        });

        var waiting = behind && !kept;
        var allowed = changed || (inUse && ticked && waiting);
        var refusal = allowed ? null : ApiErrorCodes.Validation;
        previewRefusal?.Code.ShouldBe(refusal);
        (previewRefusal is null).ShouldBe(allowed);
        var startedFrom = behind ? PromptHash.Of(Older) : NewerHash;
        var newBase = ticked ? NewerHash : startedFrom;
        var status = newBase != NewerHash && !kept ? PromptStatus.BuiltInUpdated : PromptStatus.Custom;
        if (allowed)
        {
            (await SavedOfAsync(response)).ShouldBe(new PromptSavedDto(PromptKey.Brief, status, 2));
        }
        else
        {
            (await ApiClient.ReadApiErrorAsync(response)).Code.ShouldBe(refusal);
        }

        (await RowsAsync(project)).ShouldBe((allowed ? 2 : 1, allowed ? newBase : startedFrom, kept ? NewerHash : null));
        object? tookInOnTheEvent = waiting ? ticked : null;
        object?[] recorded = allowed ? [tookInOnTheEvent] : [];
        var events = ((RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>()).Events;
        events.Where(e => e.ProjectId == project && e.Name == UsageEventNames.PromptSaved)
            .Select(e => e.Properties.GetValueOrDefault(UsageProps.TookIn))
            .ShouldBe(recorded);
    }

    [Test]
    public async Task Save_WhenOnTheBuiltInWithNoStartingVersion_ShouldStartFromTheCurrentBuiltIn()
    {
        var project = await ProjectAsync();
        await SeedAsync(project, inUse: false);

        var saved = await SavedAsync(project, "Written from the built-in.");

        saved.Status.ShouldBe(PromptStatus.Custom);
        (await RowsAsync(project)).NewestBase.ShouldBe(NewerHash);
    }

    // An applied update is as before: the tick and the started-from version are not read, and the kept mark stays.
    [Test]
    public async Task Save_WhenAnUpdateIsApplied_ShouldIgnoreTheTickAndKeepTheMark()
    {
        var project = await ProjectAsync();
        await SeedAsync(project, inUse: false, kept: true);
        using var scope = Host.Services.CreateScope();
        var writes = scope.ServiceProvider.GetRequiredService<IPromptWrites>();

        var saved = await writes.SaveAsync(
            project, PromptKey.Brief,
            new PromptSaveDto("Merged.", "Applied.", PromptVersionSource.BuiltInUpdate, BuiltIn: NewerRef, TookInBuiltIn: "nonsense", FromVersion: 9),
            new PromptBase(null, NewerRef));

        saved.Status.ShouldBe(PromptStatus.Custom);
        (await RowsAsync(project)).ShouldBe((2, NewerHash, NewerHash));
    }

    [Test]
    public async Task PreviewAsync_WhenTheExpectedBuiltInIsStale_ShouldConflictAsTheSaveDoes()
    {
        var project = await ProjectAsync();
        using var scope = Host.Services.CreateScope();
        var preview = scope.ServiceProvider.GetRequiredService<IPromptSavePreview>();

        var refused = await Should.ThrowAsync<ApiException>(
            () => preview.PreviewAsync(project, PromptKey.Brief, "Edited.", "A change.", new PromptBase(null, OlderRef)));

        refused.Code.ShouldBe(ApiErrorCodes.Conflict);
    }

    [TestCase("built-in", ApiErrorCodes.Validation)]
    [TestCase("built-in@00000000", ApiErrorCodes.Conflict)]
    public async Task PreviewAsync_WhenTickedRefIsWrong_ShouldRefuseAsTheSaveDoes(string tookInBuiltIn, string code)
    {
        var project = await ProjectAsync();
        await SeedAsync(project);
        using var scope = Host.Services.CreateScope();
        var preview = scope.ServiceProvider.GetRequiredService<IPromptSavePreview>();

        var refused = await Should.ThrowAsync<ApiException>(
            () => preview.PreviewAsync(project, PromptKey.Brief, "Edited.", "A change.", new PromptBase(1, NewerRef), tookInBuiltIn: tookInBuiltIn));

        refused.Code.ShouldBe(code);
    }

    [Test]
    public async Task UseVersion_WhenOlderNeverTookTheUpdate_ShouldWaitAgain()
    {
        var project = await ProjectAsync();
        await SeedAsync(project);
        await SavedAsync(project, "Merged by hand.", NewerRef);
        var cleared = await WaitingAsync(project);

        var used = await UsedAsync(project, 1);

        cleared.ShouldBe(0);
        used.ShouldBe(new PromptSavedDto(PromptKey.Brief, PromptStatus.BuiltInUpdated, 1));
        (await WaitingAsync(project)).ShouldBe(1);
    }

    [Test]
    public async Task UseVersion_WhenKept_ShouldSayCustom()
    {
        var project = await ProjectAsync();
        await SeedAsync(project, kept: true);

        var used = await UsedAsync(project, 1);

        used.ShouldBe(new PromptSavedDto(PromptKey.Brief, PromptStatus.Custom, 1));
        (await WaitingAsync(project)).ShouldBe(0);
    }

    [TestCase("v1", ApiErrorCodes.Validation)]
    [TestCase("built-in", ApiErrorCodes.Validation)]
    [TestCase("built-in@00000000", ApiErrorCodes.Conflict)]
    public async Task KeepMine_WhenTheRefIsWrong_ShouldRefuseAndKeepNothing(string builtIn, string code)
    {
        var project = await ProjectAsync();
        await SeedAsync(project);
        using var scope = Host.Services.CreateScope();
        var writes = scope.ServiceProvider.GetRequiredService<IPromptWrites>();

        var refused = await Should.ThrowAsync<ApiException>(() => writes.KeepMineAsync(project, PromptKey.Brief, builtIn));

        refused.Code.ShouldBe(code);
        (await RowsAsync(project)).Kept.ShouldBeNull();
    }

    [Test]
    public async Task KeepMine_WhenTheRefIsCurrent_ShouldKeep()
    {
        var project = await ProjectAsync();
        await SeedAsync(project);
        using var scope = Host.Services.CreateScope();
        var writes = scope.ServiceProvider.GetRequiredService<IPromptWrites>();

        var kept = await writes.KeepMineAsync(project, PromptKey.Brief, NewerRef);

        kept.ShouldBe(new PromptSavedDto(PromptKey.Brief, PromptStatus.Custom, 1));
        (await RowsAsync(project)).Kept.ShouldBe(NewerHash);
    }
}
