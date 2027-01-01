using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using ShipLean.Application.Features.Prompts.Writes;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Prompts;
using ShipLean.WebApi.Features.Prompts;

namespace ShipLean.WebApi.Tests.Prompts;

// P5: the startup snapshot of the 14 built-ins. The host has already started, so the first read here is the first request after start.
[TestFixture]
public class PromptSnapshotTests : ApiFixture
{
    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.RemoveAll<IBuiltInPrompts>();
        services.AddSingleton<IBuiltInPrompts>(_ => new ChangedBuiltInPrompts(
            new BuiltInPrompts(),
            new Dictionary<PromptKey, string>(),
            new Dictionary<PromptKey, IReadOnlyList<PromptFile>> { [PromptKey.Retro] = [new PromptFile("shipped.md", "One.\r\nTwo.")] }));
    };

    private async Task<int> RowsAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<int>("SELECT count(*)::int FROM prompt_built_in");
    }

    [Test]
    public async Task Startup_ShouldStoreFourteenBuiltIns()
    {
        (await RowsAsync()).ShouldBe(14);
    }

    [Test]
    public async Task Startup_WhenRunTwice_ShouldNotDuplicate()
    {
        var snapshotter = Host.Services.GetServices<IHostedService>().OfType<PromptBuiltInSnapshotter>().ShouldHaveSingleItem();

        await snapshotter.StartAsync(CancellationToken.None);

        (await RowsAsync()).ShouldBe(14);
    }

    [Test]
    public async Task Snapshot_WhenABuiltInHasFiles_ShouldStoreThem()
    {
        await using var connection = await OpenDatabaseAsync();

        var stored = await connection.QuerySingleAsync<string>("SELECT files::text FROM prompt_built_in WHERE prompt = 'retro'");
        var withFiles = await connection.QueryAsync<string>("SELECT prompt FROM prompt_built_in WHERE files <> '[]' ORDER BY prompt");

        PromptFileRules.FromJson(stored).ShouldBe([new PromptFile("shipped.md", "One.\nTwo.")]);
        // The two demo prompts ship with files of their own; retro's are this fixture's.
        withFiles.ShouldBe(["featureDemo", "retro", "sprintDemo"]);
    }

    [Test]
    public async Task Startup_ShouldFinishBeforeTheHostServes()
    {
        using var response = await Api.GetAsync($"api/projects/{SeedIds.Projects.Ship}/prompts");

        response.IsSuccessStatusCode.ShouldBeTrue();
        (await RowsAsync()).ShouldBe(14);
    }
}
