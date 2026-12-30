using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Prompts;
using ShipLean.WebApi.Features.Prompts;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Prompts;

// Saving and reading a prompt's files over the real routes. The built-in of Brief has a changed text (a new release) and the built-in
// of Retro comes with a file.
[TestFixture]
public class PromptFileWritesTests : ApiFixture
{
    private const string ChangedBrief = "A newer built-in brief.";
    private const string OtherBuiltIn = "built-in@00000000";
    private static readonly PromptFile Clips = new("recording-clips.md", "Record it.\n");
    private static readonly PromptFile Stage = new("stage.py", "print(1)\n");
    private static readonly PromptFile Shipped = new("shipped.md", "Comes with ShipLean.\n");
    private static readonly string BriefRef = PromptVersionRef.OfBuiltIn(PromptHash.Of(ChangedBrief)).ToString();
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.RemoveAll<IBuiltInPrompts>();
        services.AddSingleton<IBuiltInPrompts>(_ => new ChangedBuiltInPrompts(
            new BuiltInPrompts(),
            new Dictionary<PromptKey, string> { [PromptKey.Brief] = ChangedBrief },
            new Dictionary<PromptKey, IReadOnlyList<PromptFile>> { [PromptKey.Retro] = [Shipped] }));
    };

    private async Task<Guid> ArrangeProjectAsync(ProjectRole role = ProjectRole.Admin)
    {
        await using var database = await OpenDatabaseAsync();
        return (await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, role))).Id;
    }

    private async Task<HttpResponseMessage> SaveAsync(
        Guid project, string prompt, string text, IReadOnlyList<PromptFile>? files = null, string source = "editor", string? basedOn = null, string? builtIn = null)
        => await Api.PostJsonAsync($"api/projects/{project}/prompts/{prompt}/versions", new { text, note = "A change.", source, files, basedOn, builtIn });

    private async Task SavedAsync(Guid project, string prompt, string text, IReadOnlyList<PromptFile>? files = null)
    {
        using var response = await SaveAsync(project, prompt, text, files);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private static async Task<ApiError> ErrorOfAsync(HttpResponseMessage response)
    {
        response.IsSuccessStatusCode.ShouldBeFalse(await response.Content.ReadAsStringAsync());
        return await ApiClient.ReadApiErrorAsync(response);
    }

    private async Task<T> ReadAsync<T>(string route)
    {
        using var response = await Api.GetAsync(route);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return JsonSerializer.Deserialize<T>(body, Wire)!;
    }

    private async Task<PromptDto> PromptAsync(Guid project, PromptKey key)
        => (await ReadAsync<PromptsPageDto>($"api/projects/{project}/prompts")).Stages.SelectMany(stage => stage.Prompts).Single(prompt => prompt.Key == key);

    private async Task<IReadOnlyList<PromptVersionDto>> HistoryAsync(Guid project, string prompt)
        => (await ReadAsync<PromptHistoryDto>($"api/projects/{project}/prompts/{prompt}/history")).Versions;

    private static List<PromptFile> Of(IReadOnlyList<PromptFileDto> files) => [.. files.Select(file => new PromptFile(file.Name, file.Text))];

    private async Task<int> VersionsAsync(Guid project)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<int>("SELECT count(*)::int FROM prompt_version WHERE project_id = @project", new { project });
    }

    private async Task SeedOldBaseAsync(Guid project, PromptKey key, params PromptFile[] files)
        => await new PromptVersionBuilder(project, key).WithText("Mine.").WithFiles(files).WithBuiltInText("The old built-in.")
            .WithCreatedBy(SeedIds.Users.Joel).InUse().InsertAsync(ConnectionString);

    [Test]
    public async Task Save_WhenItHasFiles_ShouldReturnThemInOrder()
    {
        var project = await ArrangeProjectAsync();

        await SavedAsync(project, "guide", "Text.", [Stage with { Text = "print(1)\r\n" }, Clips]);

        var prompt = await PromptAsync(project, PromptKey.Guide);
        Of(prompt.Custom!.Files).ShouldBe([Stage, Clips]);
        prompt.Custom.Files[0].Bytes.ShouldBe(9);
        prompt.Custom.Files[0].SizeLabel.ShouldBe("0 KB");
        prompt.InUseRef.ShouldBe("v1");
        prompt.BuiltInRef.ShouldBe(PromptVersionRef.OfBuiltIn(prompt.BuiltInHash).ToString());
        Of((await HistoryAsync(project, "guide"))[0].Files).ShouldBe([Stage, Clips]);
    }

    [Test]
    public async Task Page_WhenTheBuiltInHasFiles_ShouldReturnThem()
    {
        var project = await ArrangeProjectAsync();

        var prompt = await PromptAsync(project, PromptKey.Retro);

        Of(prompt.BuiltInFiles).ShouldBe([Shipped]);
        prompt.InUseRef.ShouldBe(prompt.BuiltInRef);
    }

    [Test]
    public async Task Save_WhenOnlyAFileChanged_ShouldMakeAVersion()
    {
        var project = await ArrangeProjectAsync();
        await SavedAsync(project, "guide", "Text.", [Clips]);

        await SavedAsync(project, "guide", "Text.", [Clips with { Text = "Record it twice.\n" }]);

        (await VersionsAsync(project)).ShouldBe(2);
    }

    [Test]
    public async Task Save_WhenTheSameIsSavedTwice_ShouldSayNothingChanged()
    {
        var project = await ArrangeProjectAsync();
        await SavedAsync(project, "guide", "Text.", [Clips]);

        using var response = await SaveAsync(project, "guide", "Text.", [Clips]);

        (await ErrorOfAsync(response)).Error.ShouldBe("Nothing changed from the version in use.");
        (await VersionsAsync(project)).ShouldBe(1);
    }

    [Test]
    public async Task Save_WhenFilesAreLeftOut_ShouldKeepThoseInUse()
    {
        var project = await ArrangeProjectAsync();
        await SavedAsync(project, "guide", "Text.", [Clips]);

        await SavedAsync(project, "guide", "New text.");
        await SavedAsync(project, "retro", "My retro.");

        Of((await PromptAsync(project, PromptKey.Guide)).Custom!.Files).ShouldBe([Clips]);
        Of((await PromptAsync(project, PromptKey.Retro)).Custom!.Files).ShouldBe([Shipped]);
    }

    [Test]
    public async Task Save_WhenFilesIsEmpty_ShouldRemoveThem()
    {
        var project = await ArrangeProjectAsync();
        await SavedAsync(project, "guide", "Text.", [Clips]);

        await SavedAsync(project, "guide", "Text.", []);

        (await PromptAsync(project, PromptKey.Guide)).Custom!.Files.ShouldBeEmpty();
    }

    [Test]
    public async Task Save_WhenAFileIsRefused_ShouldNameItsPlaceAndWriteNothing()
    {
        var project = await ArrangeProjectAsync();

        using var response = await SaveAsync(project, "guide", "Text.", [Clips, new PromptFile("no extension", "Text.")]);

        var error = await ErrorOfAsync(response);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe("files[1]");
        (await VersionsAsync(project)).ShouldBe(0);
    }

    [Test]
    public async Task Save_WhenAnotherAdminSavedFirst_ShouldConflict()
    {
        var project = await ArrangeProjectAsync();
        var shown = (await PromptAsync(project, PromptKey.Guide)).InUseRef;
        await SavedAsync(project, "guide", "Theirs.", [Clips]);

        using var response = await SaveAsync(project, "guide", "Mine.", basedOn: shown);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ErrorOfAsync(response)).Error.ShouldBe("v1 is now in use. Copy what you need, then reload.");
        (await VersionsAsync(project)).ShouldBe(1);
    }

    [Test]
    public async Task Save_WhenSomeoneWentBackToAnEarlierVersion_ShouldSayItIsInUse()
    {
        var project = await ArrangeProjectAsync();
        await SavedAsync(project, "guide", "One.");
        await SavedAsync(project, "guide", "Two.");
        using var use = await Api.PostJsonAsync($"api/projects/{project}/prompts/guide/versions/1/use", null);

        using var response = await SaveAsync(project, "guide", "Mine.", basedOn: "v2");

        (await ErrorOfAsync(response)).Error.ShouldBe("v1 is now in use. Copy what you need, then reload.");
    }

    [Test]
    public async Task Update_WhenOnlyTheNewBuiltInHasFiles_ShouldBeRefusedWithoutThem()
    {
        var project = await ArrangeProjectAsync();
        await SeedOldBaseAsync(project, PromptKey.Retro);
        var builtIn = PromptVersionRef.OfBuiltIn(PromptHash.Of(new BuiltInPrompts().Text(PromptKey.Retro), [Shipped])).ToString();

        using var response = await SaveAsync(project, "retro", "Merged.", source: "builtInUpdate", basedOn: "v1", builtIn: builtIn);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorOfAsync(response)).Field.ShouldBe("files");
        (await VersionsAsync(project)).ShouldBe(1);
    }

    [Test]
    public async Task Update_WhenBuiltInIsNotNamed_ShouldConflict()
    {
        var project = await ArrangeProjectAsync();
        await SeedOldBaseAsync(project, PromptKey.Brief);

        using var response = await SaveAsync(project, "brief", "Merged.", source: "builtInUpdate", basedOn: "v1");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ErrorOfAsync(response)).Error.ShouldBe("Reload the page, then apply the update again.");
        (await VersionsAsync(project)).ShouldBe(1);
    }

    [Test]
    public async Task Update_WhenItSendsItsFiles_ShouldSaveThem()
    {
        var project = await ArrangeProjectAsync();
        await SeedOldBaseAsync(project, PromptKey.Brief, Clips);

        using var response = await SaveAsync(project, "brief", "Merged.", [Stage], "builtInUpdate", "v1", BriefRef);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var prompt = await PromptAsync(project, PromptKey.Brief);
        prompt.InUseRef.ShouldBe("v2");
        Of(prompt.Custom!.Files).ShouldBe([Stage]);
    }

    [Test]
    public async Task Save_WhenTheBuiltInChangedSinceThePageOpened_ShouldConflict()
    {
        var project = await ArrangeProjectAsync();

        using var response = await SaveAsync(project, "guide", "Mine.", basedOn: OtherBuiltIn);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ErrorOfAsync(response)).Error.ShouldBe("The built-in changed since you opened this prompt. Copy what you need, then reload.");
        (await VersionsAsync(project)).ShouldBe(0);
    }

    [Test]
    public async Task Update_WhenTheBuiltInChangedSinceItWasReviewed_ShouldConflict()
    {
        var project = await ArrangeProjectAsync();
        await SeedOldBaseAsync(project, PromptKey.Brief);

        using var response = await SaveAsync(project, "brief", "Merged.", source: "builtInUpdate", basedOn: "v1", builtIn: OtherBuiltIn);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await VersionsAsync(project)).ShouldBe(1);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Update_WhenAnOldTabSendsNoRefs_ShouldConflict(bool withFiles)
    {
        var project = await ArrangeProjectAsync();
        await SeedOldBaseAsync(project, PromptKey.Brief, Clips);

        using var response = await SaveAsync(project, "brief", "Merged.", withFiles ? [Stage] : null, "builtInUpdate");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ErrorOfAsync(response)).Error.ShouldBe("Reload the page, then apply the update again.");
        (await VersionsAsync(project)).ShouldBe(1);
    }

    [Test]
    public async Task Update_WhenFilesAreLeftOutButExist_ShouldBeRefused()
    {
        var project = await ArrangeProjectAsync();
        await SeedOldBaseAsync(project, PromptKey.Brief, Clips);

        using var response = await SaveAsync(project, "brief", "Merged.", source: "builtInUpdate", basedOn: "v1", builtIn: BriefRef);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorOfAsync(response)).Field.ShouldBe("files");
        (await VersionsAsync(project)).ShouldBe(1);
    }

    [Test]
    public async Task Page_WhenTheBuiltInRemovedAFileYouChanged_ShouldNotApplyCleanly()
    {
        var project = await ArrangeProjectAsync();
        await new PromptVersionBuilder(project, PromptKey.Brief).WithText("The old built-in.").WithFiles(Clips).WithBuiltInText("The old built-in.")
            .WithBuiltInFiles(Clips with { Text = "Before.\n" }).InUse().InsertAsync(ConnectionString);

        var update = (await PromptAsync(project, PromptKey.Brief)).Update!;

        Of(update.MergedFiles).ShouldBe([Clips]);
        update.TextAppliesCleanly.ShouldBeTrue();
        update.AppliesCleanly.ShouldBeFalse();
    }

    [Test]
    public async Task UseVersion_WhenAnEarlierOneHadOtherFiles_ShouldBringThemBack()
    {
        var project = await ArrangeProjectAsync();
        await SavedAsync(project, "guide", "One.", [Clips]);
        await SavedAsync(project, "guide", "Two.", [Stage]);

        using var response = await Api.PostJsonAsync($"api/projects/{project}/prompts/guide/versions/1/use", null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var prompt = await PromptAsync(project, PromptKey.Guide);
        prompt.InUseRef.ShouldBe("v1");
        Of(prompt.Custom!.Files).ShouldBe([Clips]);
    }

    [Test]
    public async Task UseBuiltIn_WhenMineHadFiles_ShouldKeepThemOnTheVersion()
    {
        var project = await ArrangeProjectAsync();
        await SavedAsync(project, "guide", "One.", [Clips]);

        using var response = await Api.PostJsonAsync($"api/projects/{project}/prompts/guide/use-built-in", null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var prompt = await PromptAsync(project, PromptKey.Guide);
        prompt.BuiltInFiles.ShouldBeEmpty();
        Of(prompt.Custom!.Files).ShouldBe([Clips]);
    }

    [Test]
    public async Task KeepMine_WhenMineHasFiles_ShouldKeepThem()
    {
        var project = await ArrangeProjectAsync();
        await SeedOldBaseAsync(project, PromptKey.Brief, Clips);

        using var response = await Api.PostJsonAsync($"api/projects/{project}/prompts/brief/update/keep", null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var prompt = await PromptAsync(project, PromptKey.Brief);
        prompt.Status.ShouldBe(PromptStatus.Custom);
        Of(prompt.Custom!.Files).ShouldBe([Clips]);
    }

    [Test]
    public async Task Save_WhenAVersionIsFromBeforeTheRelease_ShouldStillWork()
    {
        var project = await ArrangeProjectAsync();
        var hash = PromptHash.Of("The old built-in.");
        await using (var database = await OpenDatabaseAsync())
        {
            var id = Guid.NewGuid();
            await database.ExecuteAsync(
                """
                INSERT INTO prompt_built_in (prompt, hash, text, first_seen_at) VALUES ('guide', @hash, 'The old built-in.', now()) ON CONFLICT DO NOTHING;
                INSERT INTO prompt_version (id, project_id, prompt, number, text, base_hash, note, source, created_at)
                VALUES (@id, @project, 'guide', 1, 'Old.', @hash, '', 'editor', now());
                INSERT INTO project_prompt (project_id, prompt, in_use_version_id, updated_at) VALUES (@project, 'guide', @id, now());
                """,
                new { id, project, hash });
        }

        await SavedAsync(project, "guide", "New.");

        var history = await HistoryAsync(project, "guide");
        history.Count.ShouldBe(2);
        history.ShouldAllBe(version => version.Files.Count == 0);
    }

    [Test]
    public async Task Save_WhenTheCallerIsNotAnAdmin_ShouldBeRefused()
    {
        var project = await ArrangeProjectAsync(ProjectRole.Member);

        using var response = await SaveAsync(project, "guide", "Text.", [Clips]);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await VersionsAsync(project)).ShouldBe(0);
    }
}
