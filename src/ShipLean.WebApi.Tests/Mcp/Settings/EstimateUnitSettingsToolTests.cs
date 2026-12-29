using System.Text.Json;
using Dapper;
using ShipLean.Contracts.Refs;
using ShipLean.TestSupport.Builders;

namespace ShipLean.WebApi.Tests.Mcp.Settings;

// estimate_unit in the sprints section of project_settings and update_project_settings.
[TestFixture]
public class EstimateUnitSettingsToolTests : SettingsToolFixture
{
    private const string Tool = "update_project_settings";

    [Test]
    public async Task Update_WhenSwitchingToTokens_ShouldSayHowManyTagsBecomeEstimatesAndSave()
    {
        var project = await ProjectAsync();
        await using var database = await OpenDatabaseAsync();
        var item = await new WorkItemBuilder(project.Id).WithType("task").WithState(project.State(WorkItemTypeId.Task, "New")).WithTags("ctx:60k").InsertAsync(database);
        (await SettingsAsync(project, "sprints")).GetProperty("estimate_unit").GetString().ShouldBe("points");
        const string Arguments = """{"sprints":{"estimate_unit":"tokens"}}""";

        var preview = await OkAsync(Tool, project, Arguments);
        await OkAsync(Tool, project, Arguments, plan: preview.GetProperty("plan").GetString());

        preview.GetRawText().ShouldContain("1 item has a ctx: tag. The tag is removed, and becomes the estimate if the item has none.");
        var change = preview.GetProperty("changes").EnumerateArray().Single();
        change.GetProperty("field").GetString().ShouldBe("estimate_unit");
        change.GetProperty("to").GetString().ShouldBe("tokens");
        (await SettingsAsync(project, "sprints")).GetProperty("estimate_unit").GetString().ShouldBe("tokens");
        (await database.ExecuteScalarAsync<long?>("SELECT estimate_tokens FROM work_item WHERE id = @item", new { item })).ShouldBe(60_000);
    }

    [Test]
    public async Task Update_WhenSeveralItemsAreTagged_ShouldSayAnExistingEstimateStays()
    {
        var project = await ProjectAsync();
        await using var database = await OpenDatabaseAsync();
        var builder = new WorkItemBuilder(project.Id).WithType("task").WithState(project.State(WorkItemTypeId.Task, "New")).WithTags("ctx:60k");
        var estimated = await builder.InsertAsync(database);
        await database.ExecuteAsync("UPDATE work_item SET estimate_tokens = 7 WHERE id = @estimated", new { estimated });
        await new WorkItemBuilder(project.Id).WithType("task").WithState(project.State(WorkItemTypeId.Task, "New")).WithTags("ctx:80k").InsertAsync(database);

        var preview = await OkAsync(Tool, project, """{"sprints":{"estimate_unit":"tokens"}}""");

        preview.GetRawText().ShouldContain("2 items have a ctx: tag. The tags are removed, and become the estimate of each item that has none.");
    }

    [Test]
    public async Task Update_WhenNothingIsTagged_ShouldSayNothingAboutTags()
    {
        var project = await ProjectAsync();

        var preview = await OkAsync(Tool, project, """{"sprints":{"estimate_unit":"tokens"}}""");

        preview.GetRawText().ShouldNotContain("ctx:");
    }

    [Test]
    public async Task Update_WhenUnitIsUnknown_ShouldRefuse()
    {
        var project = await ProjectAsync();

        var reply = await CallAsync(Tool, project, """{"sprints":{"estimate_unit":"hours"}}""");

        Error(reply).Field.ShouldBe("sprints.estimate_unit");
    }
}
