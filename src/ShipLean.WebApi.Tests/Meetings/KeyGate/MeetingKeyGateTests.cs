using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Meetings.KeyGate;

// The generic tools resolve a key through ItemResolver: with Meetings off in the project, a meeting key is refused with meetings_disabled by link, comment,
// attach_markdown, read_attachment and get_work_item alike; with it on they work; turning it off and on again leaves the meeting as it was.
[TestFixture]
public class MeetingKeyGateTests : McpFixture
{
    private string _meeting = null!;
    private string _feature = null!;

    protected override bool WithProbeTools => false;

    [OneTimeSetUp]
    public async Task ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        _meeting = (await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Gate key meeting").InsertAsync(connection)).Key;
        var feature = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").WithTitle("Link target").InsertAsync(connection);
        _feature = await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @feature", new { feature });
    }

    private async Task SetAsync(bool enabled)
    {
        await using var connection = await OpenDatabaseAsync();
        await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Ship, enabled);
    }

    private async Task<McpReply> CallAsync(string tool, string arguments)
        => await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), tool, arguments);

    private string[][] Calls() =>
    [
        ["link", $$"""{"item":"{{_meeting}}","to":"{{_feature}}"}"""],
        ["comment", $$"""{"item":"{{_meeting}}","text":"A note"}"""],
        ["attach_markdown", $$"""{"feature":"{{_meeting}}","name":"notes.md","content":"# Notes"}"""],
        ["read_attachment", $$"""{"item":"{{_meeting}}","name":"notes.md"}"""],
        ["get_work_item", $$"""{"key":"{{_meeting}}"}"""],
    ];

    [Test]
    public async Task GenericTools_WhenMeetingsOff_ShouldRefuseAMeetingKeyWithMeetingsDisabled()
    {
        await SetAsync(true);
        (await CallAsync("attach_markdown", Calls()[2][1])).IsToolError().ShouldBeFalse();
        await SetAsync(false);

        var codes = new List<string?>();
        foreach (var call in Calls())
        {
            var reply = await CallAsync(call[0], call[1]);
            reply.IsToolError().ShouldBeTrue(call[0]);
            codes.Add(reply.Structured().GetProperty("error").GetProperty("code").GetString());
        }

        codes.ShouldBe(Enumerable.Repeat<string?>(ApiErrorCodes.MeetingsDisabled, 5));
    }

    [Test]
    public async Task GenericTools_WhenMeetingsOn_ShouldWorkOnAMeetingKey()
    {
        await SetAsync(true);

        var results = new List<bool>();
        foreach (var call in Calls())
        {
            results.Add((await CallAsync(call[0], call[1])).IsToolError());
        }

        results.ShouldBe(Enumerable.Repeat(false, 5));
    }

    [Test]
    public async Task GetWorkItem_WhenMeetingsOffThenOn_ShouldReturnTheSameMeeting()
    {
        await SetAsync(true);
        var before = (await CallAsync("get_work_item", Calls()[4][1])).Structured().GetProperty("title").GetString();
        await SetAsync(false);
        (await CallAsync("get_work_item", Calls()[4][1])).IsToolError().ShouldBeTrue();
        await SetAsync(true);

        var after = (await CallAsync("get_work_item", Calls()[4][1])).Structured().GetProperty("title").GetString();

        after.ShouldBe(before);
    }

    [Test]
    public async Task GenericTools_WhenMeetingsOff_ShouldStillWorkOnAWorkItemKey()
    {
        await SetAsync(false);

        var reply = await CallAsync("get_work_item", $$"""{"key":"{{_feature}}"}""");

        reply.IsToolError().ShouldBeFalse();
    }
}
