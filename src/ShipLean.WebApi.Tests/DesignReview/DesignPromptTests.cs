using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.DesignReview;

// The design prompt: a built-in guide, resolvable, savable as a project version and listed in Ways of working under Shape.
[TestFixture]
public class DesignPromptTests : ApiFixture
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private async Task<Guid> ArrangeProjectAsync()
    {
        await using var database = await OpenDatabaseAsync();
        return (await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin))).Id;
    }

    private async Task<ResolvedPrompt> ResolveAsync(Guid project)
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IPromptResolver>().ResolveAsync(new PromptRequest(project, PromptKey.Design));
    }

    [Test]
    public async Task Prompts_WhenResolved_ShouldServeTheBuiltInDesignGuide()
    {
        var project = await ArrangeProjectAsync();

        var resolved = await ResolveAsync(project);

        resolved.Key.ShouldBe(PromptKey.Design);
        resolved.Version.ShouldBeNull();
        resolved.Text.ShouldStartWith("# Making a design people can review");
        resolved.BuiltInHash.ShouldBe(Host.Services.GetRequiredService<IBuiltInPrompts>().Hash(PromptKey.Design));
    }

    [Test]
    public async Task Prompts_WhenAProjectSavesADesignVersion_ShouldServeIt()
    {
        var project = await ArrangeProjectAsync();

        using var saved = await Api.PostJsonAsync($"api/projects/{project}/prompts/design/versions", new { text = "Our own design guide.", note = "House style.", source = "editor" });
        var resolved = await ResolveAsync(project);

        saved.StatusCode.ShouldBe(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        (resolved.Text, resolved.Version).ShouldBe(("Our own design guide.", 1));
    }

    [Test]
    public async Task WaysOfWorking_WhenRead_ShouldListDesignInShape()
    {
        var project = await ArrangeProjectAsync();

        using var response = await Api.GetAsync($"api/projects/{project}/prompts");
        var page = JsonSerializer.Deserialize<PromptsPageDto>(await response.Content.ReadAsStringAsync(), Wire)!;

        var shape = page.Stages.Single(s => s.Id == PromptStage.Shape);
        shape.Prompts.Select(p => p.Key).ShouldBe([PromptKey.Work, PromptKey.Design]);
        shape.Prompts.Single(p => p.Key == PromptKey.Design).Name.ShouldBe("Design guide");
    }

    [Test]
    public async Task Startup_WhenSnapshotted_ShouldStoreTheDesignBuiltIn()
    {
        await using var database = await OpenDatabaseAsync();

        var rows = await database.QuerySingleAsync<int>("SELECT count(*)::int FROM prompt_built_in WHERE prompt = 'design'");

        rows.ShouldBeGreaterThan(0);
    }
}
