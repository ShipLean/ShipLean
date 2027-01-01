using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Prompts;
using ShipLean.WebApi.Features.Prompts;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Prompts;

// The menu's count and the page's waiting change. This host runs a later release, where the Report built-in has changed. Each test has its
// own project, which Joel administers and Priya is a member of unless it says otherwise.
[TestFixture]
public class PromptMarkTests : ApiFixture
{
    private const string Older = "The built-in of an earlier release.\n";

    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private readonly BuiltInPrompts _released = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
        services.AddSingleton<IBuiltInPrompts>(new ChangedBuiltInPrompts(new BuiltInPrompts(), new Dictionary<PromptKey, string> { [PromptKey.Report] = "A newer report built-in." }));

    private static string Route(Guid project, string tail = "") => $"api/projects/{project}/prompts{tail}";

    private async Task<Guid> ProjectAsync()
    {
        await using var database = await OpenDatabaseAsync();
        return (await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member))).Id;
    }

    private Task<Guid> BehindAsync(Guid project, PromptKey key) => new PromptVersionBuilder(project, key).WithBuiltInText(Older).InUse().InsertAsync(ConnectionString);

    private async Task<T> GetAsync<T>(string route, TestUser? actingAs = null)
    {
        using var response = await (actingAs is null ? Api : Api.ActingAs(actingAs)).GetAsync(route);
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonSerializer.Deserialize<T>(text, Wire)!;
    }

    private async Task<int> CountAsync(Guid project, TestUser? actingAs = null) => (await GetAsync<PromptMarkDto>(Route(project, "/mark"), actingAs)).Count;

    private async Task<PromptDto> PromptAsync(Guid project, PromptKey key)
        => (await GetAsync<PromptsPageDto>(Route(project))).Stages.SelectMany(s => s.Prompts).Single(p => p.Key == key);

    private async Task PostAsync(Guid project, string tail)
    {
        using var response = await Api.PostJsonAsync(Route(project, tail), new { });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Mark_WhenBehind_ShouldCount()
    {
        var project = await ProjectAsync();
        await BehindAsync(project, PromptKey.Guide);
        await BehindAsync(project, PromptKey.Brief);
        await new PromptVersionBuilder(project, PromptKey.Work).InUse().InsertAsync(ConnectionString);

        var count = await CountAsync(project);

        count.ShouldBe(2);
    }

    [Test]
    public async Task Mark_WhenBuiltInChangesAgain_ShouldCountAgain()
    {
        var project = await ProjectAsync();
        await new PromptVersionBuilder(project, PromptKey.Report).WithBuiltInText(Older)
            .WithKeptBuiltInHash(_released.Hash(PromptKey.Report)).InUse().InsertAsync(ConnectionString);

        var count = await CountAsync(project);

        count.ShouldBe(1);
    }

    [Test]
    public async Task Mark_WhenUsingBuiltIn_ShouldNotCount()
    {
        var project = await ProjectAsync();
        await BehindAsync(project, PromptKey.Guide);
        var before = await CountAsync(project);

        await PostAsync(project, "/guide/use-built-in");

        before.ShouldBe(1);
        (await CountAsync(project)).ShouldBe(0);
    }

    [Test]
    public async Task Mark_WhenKept_ShouldNotCount()
    {
        var project = await ProjectAsync();
        await BehindAsync(project, PromptKey.Guide);
        var before = await CountAsync(project);

        await PostAsync(project, "/guide/update/keep");

        before.ShouldBe(1);
        (await CountAsync(project)).ShouldBe(0);
    }

    [Test]
    public async Task Mark_WhenMember_ShouldBeZero()
    {
        var project = await ProjectAsync();
        await BehindAsync(project, PromptKey.Guide);

        var member = await CountAsync(project, TestUser.Priya);

        member.ShouldBe(0);
        (await CountAsync(project)).ShouldBe(1);
    }

    [Test]
    public async Task Mark_WhenNotAMember_ShouldBeNotFound()
    {
        Guid project;
        await using (var database = await OpenDatabaseAsync())
        {
            project = (await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin))).Id;
        }

        using var response = await Api.ActingAs(TestUser.Priya).GetAsync(Route(project, "/mark"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ApiClient.ReadApiErrorAsync(response)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Mark_ShouldEqualThePagesBuiltInUpdatedCount()
    {
        var project = await ProjectAsync();
        await BehindAsync(project, PromptKey.Guide);
        await BehindAsync(project, PromptKey.Report);
        await new PromptVersionBuilder(project, PromptKey.Brief).InUse().InsertAsync(ConnectionString);
        await new PromptVersionBuilder(project, PromptKey.Work).WithBuiltInText(Older)
            .WithKeptBuiltInHash(_released.Hash(PromptKey.Work)).InUse().InsertAsync(ConnectionString);
        await new PromptVersionBuilder(project, PromptKey.Lead).WithBuiltInText(Older).InsertAsync(ConnectionString);

        var count = await CountAsync(project);

        var page = await GetAsync<PromptsPageDto>(Route(project));
        var updated = page.Stages.SelectMany(s => s.Prompts).Count(p => p.Status == PromptStatus.BuiltInUpdated);
        count.ShouldBe(2);
        updated.ShouldBe(count);
    }

    [Test]
    public async Task Page_WhenPausedVersionIsBehind_ShouldSayWaiting()
    {
        var project = await ProjectAsync();
        // The base was first seen some days before the built-in that replaced it, so the label can't be taken from the wrong one.
        await new PromptVersionBuilder(project, PromptKey.Guide).WithBuiltInText("The built-in of a much earlier release.\n")
            .WithCreatedAt(TimeProvider.System.GetUtcNow().AddDays(-10)).InsertAsync(ConnectionString);
        await new PromptVersionBuilder(project, PromptKey.Work).WithBuiltInText(Older)
            .WithKeptBuiltInHash(_released.Hash(PromptKey.Work)).InsertAsync(ConnectionString);

        var paused = await PromptAsync(project, PromptKey.Guide);
        var kept = await PromptAsync(project, PromptKey.Work);

        paused.Status.ShouldBe(PromptStatus.UsingBuiltIn);
        var waiting = paused.Custom!.Waiting.ShouldNotBeNull();
        waiting.ChangedLabel.ShouldBe(TimeProvider.System.GetUtcNow().ToString("d MMM", CultureInfo.InvariantCulture));
        waiting.Patch.ShouldContain("-The built-in of a much earlier release.");
        kept.Custom!.Waiting.ShouldBeNull();
    }

    [Test]
    public async Task Page_WhenOnlyFilesChanged_ShouldListThem()
    {
        var project = await ProjectAsync();
        var current = _released.Files(PromptKey.SprintDemo);
        var changed = current[0].Name;
        PromptFile[] older = [current[0] with { Text = "An earlier file.\n" }, .. current.Skip(1)];
        await new PromptVersionBuilder(project, PromptKey.SprintDemo).WithBuiltInFiles(older).WithFiles([.. older, new PromptFile("our-notes.md", "Our own file.\n")]).InUse().InsertAsync(ConnectionString);

        var prompt = await PromptAsync(project, PromptKey.SprintDemo);

        var waiting = prompt.Custom!.Waiting.ShouldNotBeNull();
        waiting.Patch.ShouldBeEmpty();
        var file = waiting.FileChanges.ShouldHaveSingleItem();
        (file.Name, file.Change).ShouldBe((changed, PromptFileChange.Changed));
        file.Patch.ShouldContain("-An earlier file.");
    }
}
