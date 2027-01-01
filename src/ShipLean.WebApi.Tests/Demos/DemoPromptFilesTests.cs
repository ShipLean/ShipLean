using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Application.Features.Demos.Prompt;
using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Prompts;
using ShipLean.WebApi.Tests.AgentDispatch;

namespace ShipLean.WebApi.Tests.Demos;

// The demo prompt's files in the two demos ShipLean starts: the real prompt, resolver and starter.
[TestFixture]
public class DemoPromptFilesTests : ApiFixture
{
    private const string Inlined = "The files this prompt names. Where a step says to read one, read it here.";
    private static readonly string[] Files =
        ["recording-clips.md", "filming-with-subagents.md", "phone-frames.md", "slides-and-branding.md", "code-and-diagrams.md", "audio-and-assembly.md", "thumbnail.md"];

    private bool _useTool;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.RemoveAll<ISprintDemoData>();
        services.AddScoped<ISprintDemoData, SprintNamedDemoData>();
        services.RemoveAll<DemoPromptFileSettings>();
        services.AddTransient(_ => new DemoPromptFileSettings(_useTool));
    };

    [SetUp]
    public void TurnTheToolOff() => _useTool = false;

    private IBuiltInPrompts BuiltIns => Host.Services.GetRequiredService<IBuiltInPrompts>();

    // The text a demo's agent gets: from the delivery of a session ShipLean starts, or from the handover. customise arranges the project first.
    private async Task<(string Text, string ItemKey)> DemoAsync(DemoPromptChannel channel, Func<Guid, Task>? customise = null)
    {
        await using var database = await OpenDatabaseAsync();
        using var scope = Host.Services.CreateScope();
        var starter = scope.ServiceProvider.GetRequiredService<IDemoRunStarter>();
        var (projectId, sprintId, itemId) = await DemoRunArrange.NewDemoAsync(database, Api, starter);
        if (customise is not null)
        {
            await customise(projectId);
        }

        var request = DemoRunArrange.Request(projectId, sprintId, itemId);
        if (channel == DemoPromptChannel.Handover)
        {
            var handover = await starter.HandOverAsync(request, CancellationToken.None);
            return (handover.Instructions, handover.ItemKey);
        }

        (await starter.StartSessionAsync(request, CancellationToken.None)).SessionId.ShouldNotBeNull();
        var delivery = (await AgentDispatchArrange.DeliveriesAsync(database, itemId)).ShouldHaveSingleItem();
        var key = await database.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @itemId", new { itemId });
        return (AgentDispatchArrange.BodyOf(delivery)["guidance"]![0]!["body"]!.GetValue<string>(), key!);
    }

    private string List(string itemKey, string? agent, string rest)
    {
        var version = PromptVersionRef.OfBuiltIn(BuiltIns.Hash(PromptKey.SprintDemo));
        var named = agent is null ? string.Empty : $", agent `{agent}`";
        return $"`, prompt `sprintDemo`, version `{version}`, item `{itemKey}`{named} and the file's name.\n\n{rest}";
    }

    [Test]
    public async Task DemoSession_WhenTheSettingIsOff_ShouldHoldTheFilesText()
    {
        var (text, _) = await DemoAsync(DemoPromptChannel.Session);

        text.ShouldContain("\n\n## Files\n\n" + Inlined);
        foreach (var file in BuiltIns.Files(PromptKey.SprintDemo))
        {
            text.ShouldContain($"### {file.Name}\n\n");
            text.ShouldContain(file.Text.TrimEnd('\n'));
        }

        BuiltIns.Files(PromptKey.SprintDemo).Select(f => f.Name).ShouldBe(Files);
        text.ShouldNotContain("prompt_file");
    }

    [Test]
    public async Task DemoSession_WhenItIsOn_ShouldHoldTheList()
    {
        _useTool = true;

        var (text, itemKey) = await DemoAsync(DemoPromptChannel.Session);

        text.ShouldContain(List(itemKey, PromptAgents.Other, "- `recording-clips.md` ("));
        foreach (var name in Files)
        {
            text.ShouldContain($"\n- `{name}` (");
        }

        text.ShouldNotContain(Inlined);
    }

    [Test]
    public async Task Handover_WhenItIsOff_ShouldHoldTheList()
    {
        var (text, itemKey) = await DemoAsync(DemoPromptChannel.Handover);

        text.ShouldContain(List(itemKey, null, "- `recording-clips.md` ("));
        foreach (var name in Files)
        {
            text.ShouldContain($"\n- `{name}` (");
        }

        text.ShouldNotContain(Inlined);
    }

    [Test]
    public async Task Demo_WhenAFileHoldsABlank_ShouldNotFillIt()
    {
        var (text, _) = await DemoAsync(
            DemoPromptChannel.Session,
            project => new PromptVersionBuilder(project, PromptKey.SprintDemo)
                .WithText("Demo of {{sprint_name}}.")
                .WithFiles(new PromptFile("blank.md", "Keep {{sprint_name}} and {{upload_url}}."))
                .InUse()
                .InsertAsync(ConnectionString));

        text.ShouldStartWith("Demo of Sprint 23.\n\n## Files\n\n");
        text.ShouldContain("Keep {{sprint_name}} and {{upload_url}}.");
    }
}
