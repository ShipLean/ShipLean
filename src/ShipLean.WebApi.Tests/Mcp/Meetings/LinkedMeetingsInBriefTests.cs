using System.Text.Json;
using Dapper;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Plans;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Meetings;

// Linked meetings in get_work_item and get_brief: title, date and summary, never the transcript, as Joel with a read token.
[TestFixture]
public class LinkedMeetingsInBriefTests : McpFixture
{
    private const string Transcript = "Priya: the transcript line that must never be shown";
    private PlanSeedKeys _keys = null!;
    private int _taken;

    [OneTimeSetUp]
    public async Task SeedPlanAsync()
    {
        Host.ActAs(SeedIds.Users.Joel);
        _keys = await PlanTreeSeed.SeedAsync(Host.Services, SeedIds.Projects.Ship, PlanFixture.FeatureEditor);
    }

    [Test]
    public async Task GetWorkItem_ListsLinkedMeetings_NoTranscript()
    {
        var (item, key) = await NewItemAsync("story");
        await using (var connection = await OpenDatabaseAsync())
        {
            await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Kickoff").StartedAt(new(2026, 10, 19, 9, 10, 0, TimeSpan.Zero)).WithSummary("We agreed the scope.").WithTranscript(Transcript).LinkedTo(item).InsertAsync(connection);
            await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Gone").LinkedTo(item).Removed().InsertAsync(connection);
        }

        var result = await ReadAsync(key);

        var meeting = result.GetProperty("meetings").EnumerateArray().Single();
        meeting.GetProperty("title").GetString().ShouldBe("Kickoff");
        meeting.GetProperty("started_at_label").GetString().ShouldBe("Mon 19 Oct, 09:10");
        meeting.GetProperty("summary").GetString().ShouldBe("We agreed the scope.");
        result.GetRawText().ShouldNotContain(Transcript);
    }

    [Test]
    public async Task GetWorkItem_WhenNoMeetingLinked_ShouldHaveEmptyMeetings()
    {
        var (_, key) = await NewItemAsync("bug");

        var result = await ReadAsync(key);

        result.GetProperty("meetings").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task GetWorkItem_OnMeetingKey_HasNoMeetingsArray()
    {
        var (item, key) = await NewItemAsync("story");
        string meetingKey;
        await using (var connection = await OpenDatabaseAsync())
        {
            meetingKey = (await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Linked back").LinkedTo(item).InsertAsync(connection)).Key;
        }

        var result = await ReadAsync(meetingKey);

        result.TryGetProperty("meetings", out _).ShouldBeFalse();
        (await ReadAsync(key)).GetProperty("meetings").GetArrayLength().ShouldBe(1);
    }

    [Test]
    public async Task GetBriefTask_ListsMeetingsOfTaskStoryAndFeatureOnce()
    {
        var task = NextTask();
        var taskId = _keys.Ids[task];
        await using (var connection = await OpenDatabaseAsync())
        {
            var storyId = await connection.ExecuteScalarAsync<Guid>("SELECT parent_id FROM work_item WHERE id = @taskId", new { taskId });
            var featureId = _keys.Ids[_keys.Feature];
            await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Task meeting").StartedAt(new(2026, 10, 19, 9, 10, 0, TimeSpan.Zero)).WithSummary(new string('x', 700)).WithTranscript(Transcript).LinkedTo(taskId).LinkedTo(featureId).InsertAsync(connection);
            await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Story meeting").StartedAt(new(2026, 10, 20, 9, 10, 0, TimeSpan.Zero)).LinkedTo(storyId).InsertAsync(connection);
            await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Feature meeting").StartedAt(new(2026, 10, 21, 9, 10, 0, TimeSpan.Zero)).WithSummary("Feature summary").LinkedTo(featureId, meetingIsSource: false).InsertAsync(connection);
        }

        var result = await BriefAsync(task);

        var titles = result.GetProperty("meetings").EnumerateArray().Select(m => m.GetProperty("title").GetString()).ToList();
        titles.Where(title => title != "Feature only").ShouldBe(["Task meeting", "Story meeting", "Feature meeting"]);
        var markdown = result.GetProperty("markdown").GetString()!;
        markdown.ShouldContain("## Meetings");
        markdown.ShouldContain("Task meeting (Mon 19 Oct, 09:10)");
        markdown.ShouldContain("Feature summary");
        markdown.IndexOf("Task meeting (", StringComparison.Ordinal).ShouldBe(markdown.LastIndexOf("Task meeting (", StringComparison.Ordinal));
        markdown.ShouldNotContain(new string('x', 601));
        markdown.ShouldContain(new string('x', 600) + "…");
        result.GetRawText().ShouldNotContain(Transcript);
    }

    [Test]
    public async Task GetBriefFeature_ListsItsMeetings()
    {
        var featureId = _keys.Ids[_keys.Feature];
        await using (var connection = await OpenDatabaseAsync())
        {
            await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Feature only").LinkedTo(featureId).InsertAsync(connection);
        }

        var result = await BriefAsync(_keys.Feature);

        result.GetProperty("meetings").EnumerateArray().Select(m => m.GetProperty("title").GetString()).ShouldContain("Feature only");
        result.GetProperty("markdown").GetString()!.ShouldContain("## Meetings");
    }

    [Test]
    public async Task GetBrief_MeetingsOff_LeavesMeetingsOut()
    {
        var task = NextTask();
        var taskId = _keys.Ids[task];
        await using var connection = await OpenDatabaseAsync();
        await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Hidden while off").LinkedTo(taskId).InsertAsync(connection);
        var (_, itemKey) = await NewItemAsync("story");
        await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Ship, enabled: false);
        try
        {
            var brief = await BriefAsync(task);
            var item = await ReadAsync(itemKey);

            brief.TryGetProperty("meetings", out _).ShouldBeFalse();
            brief.GetProperty("markdown").GetString()!.ShouldNotContain("## Meetings");
            item.TryGetProperty("meetings", out _).ShouldBeFalse();
        }
        finally
        {
            await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Ship);
        }
    }

    private string NextTask() => _keys.Tasks.Values.ElementAt(_taken++);

    private async Task<JsonElement> BriefAsync(string item)
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "get_brief", $$"""{"item":"{{item}}"}""");
        reply.IsToolError().ShouldBeFalse(reply.ResultText());
        return reply.Structured();
    }

    private async Task<JsonElement> ReadAsync(string key)
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "get_work_item", $$"""{"key":"{{key}}"}""");
        reply.IsToolError().ShouldBeFalse(reply.ResultText());
        return reply.Structured();
    }

    private async Task<(Guid Id, string Key)> NewItemAsync(string type)
    {
        await using var connection = await OpenDatabaseAsync();
        var id = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType(type).InsertAsync(connection);
        return (id, (await connection.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id }))!);
    }
}
