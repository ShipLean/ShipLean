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

        preview.GetRawText().ShouldContain("1 ctx: tag becomes an estimate");
        var change = preview.GetProperty("changes").EnumerateArray().Single();
        change.GetProperty("field").GetString().ShouldBe("estimate_unit");
        change.GetProperty("to").GetString().ShouldBe("tokens");
        (await SettingsAsync(project, "sprints")).GetProperty("estimate_unit").GetString().ShouldBe("tokens");
        (await database.ExecuteScalarAsync<long?>("SELECT estimate_tokens FROM work_item WHERE id = @item", new { item })).ShouldBe(60_000);
    }

    [Test]
    public async Task Update_WhenUnitIsUnknown_ShouldRefuse()
    {
        var project = await ProjectAsync();

        var reply = await CallAsync(Tool, project, """{"sprints":{"estimate_unit":"hours"}}""");

        Error(reply).Field.ShouldBe("sprints.estimate_unit");
    }
}
