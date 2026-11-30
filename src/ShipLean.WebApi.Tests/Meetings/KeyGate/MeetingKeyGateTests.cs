using System.Net;
using Dapper;
using ShipLean.Contracts.Comments;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Meetings.KeyGate;

// The generic tools resolve a key through ItemResolver: with Meetings off in the project, a meeting key is refused with meetings_disabled by link, comment,
// attach_markdown, attach_file, read_attachment and get_work_item alike, and so do the REST routes by key or id; with it on they work; turning it off and on again leaves the meeting as it was.
[TestFixture]
public class MeetingKeyGateTests : McpFixture
{
    private string _meeting = null!;
    private Guid _meetingId;
    private Guid _featureId;
    private string _feature = null!;

    protected override bool WithProbeTools => false;

    [OneTimeSetUp]
    public async Task ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        (_meetingId, _meeting) = await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Gate key meeting").InsertAsync(connection);
        var feature = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").WithTitle("Link target").InsertAsync(connection);
        _featureId = feature;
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
        ["attach_file", $$"""{"feature":"{{_meeting}}","name":"a.txt","content_type":"text/plain","base64":"aGk="}"""],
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

        codes.ShouldBe(Enumerable.Repeat<string?>(ApiErrorCodes.MeetingsDisabled, 6));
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

        results.ShouldBe(Enumerable.Repeat(false, 6));
    }

    [Test]
    public async Task GetWorkItem_WhenMeetingsOffThenOn_ShouldReturnTheSameMeeting()
    {
        await SetAsync(true);
        var before = (await CallAsync("get_work_item", Calls()[5][1])).Structured().GetProperty("title").GetString();
        await SetAsync(false);
        (await CallAsync("get_work_item", Calls()[5][1])).IsToolError().ShouldBeTrue();
        await SetAsync(true);

        var after = (await CallAsync("get_work_item", Calls()[5][1])).Structured().GetProperty("title").GetString();

        after.ShouldBe(before);
    }

    [Test]
    public async Task GenericTools_WhenMeetingsOff_ShouldStillWorkOnAWorkItemKey()
    {
        await SetAsync(false);

        var reply = await CallAsync("get_work_item", $$"""{"key":"{{_feature}}"}""");

        reply.IsToolError().ShouldBeFalse();
    }

    private ApiClient Joel => Api.ActingAs(TestUser.Joel);

    private string[] RestRoutes() =>
    [
        $"api/projects/{SeedIds.Projects.Ship}/work-items/by-key/{_meeting}",
        $"api/work-items/{_meetingId}",
        $"api/work-items/{_meetingId}/comments",
        $"api/work-items/{_meetingId}/attachments",
        $"api/work-items/{_meetingId}/link-cards",
    ];

    [Test]
    public async Task RestRoutes_WhenMeetingsOff_ShouldRefuseAMeetingWithMeetingsDisabled()
    {
        await SetAsync(false);

        var codes = new List<string?>();
        foreach (var route in RestRoutes())
        {
            using var response = await Joel.GetAsync(route);
            codes.Add((await ApiClient.ReadApiErrorAsync(response)).Code);
        }
        using var comment = await Joel.PostJsonAsync($"api/work-items/{_meetingId}/comments", new CommentCreate("A note"));
        codes.Add((await ApiClient.ReadApiErrorAsync(comment)).Code);

        codes.ShouldBe(Enumerable.Repeat<string?>(ApiErrorCodes.MeetingsDisabled, RestRoutes().Length + 1));
    }

    [Test]
    public async Task RestRoutes_WhenMeetingsOn_ShouldServeAMeeting()
    {
        await SetAsync(true);

        foreach (var route in RestRoutes())
        {
            using var response = await Joel.GetAsync(route);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, route);
        }
    }

    [Test]
    public async Task RestRoutes_WhenMeetingsOffAndNotSignedIn_ShouldNotAnswerMeetingsDisabled()
    {
        await SetAsync(false);

        using var response = await Api.GetAsync($"api/work-items/{_meetingId}");

        response.StatusCode.ShouldNotBe(HttpStatusCode.OK);
        (await ApiClient.ReadApiErrorAsync(response)).Code.ShouldNotBe(ApiErrorCodes.MeetingsDisabled);
    }

    [Test]
    public async Task RestRoutes_WhenMeetingsOff_ShouldStillServeAWorkItem()
    {
        await SetAsync(false);

        foreach (var route in new[] { $"api/projects/{SeedIds.Projects.Ship}/work-items/by-key/{_feature}", $"api/work-items/{_featureId}", $"api/work-items/{_featureId}/comments" })
        {
            using var response = await Joel.GetAsync(route);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, route);
        }
    }

    [Test]
    public async Task LinkToAMeeting_WhenMeetingsOff_ShouldBeRefusedOverRestAndMcp()
    {
        await SetAsync(false);

        using var rest = await Joel.PostJsonAsync($"api/work-items/{_featureId}/work-item-links", new { targetKey = _meeting, type = "related" });
        (await ApiClient.ReadApiErrorAsync(rest)).Code.ShouldBe(ApiErrorCodes.MeetingsDisabled);
        var mcp = await CallAsync("link", $$"""{"item":"{{_feature}}","to":"{{_meeting}}"}""");
        mcp.IsToolError().ShouldBeTrue();
        mcp.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.MeetingsDisabled);
    }

    [Test]
    public async Task LinkToAMeeting_WhenMeetingsOn_ShouldWorkOverRest()
    {
        await SetAsync(true);

        using var rest = await Joel.PostJsonAsync($"api/work-items/{_featureId}/work-item-links", new { targetKey = _meeting, type = "duplicate" });

        rest.StatusCode.ShouldBe(HttpStatusCode.Created, await rest.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task AttachmentCheckBeforeUpload_WhenMeetingsOffOnAMeeting_ShouldBeRefused()
    {
        await SetAsync(false);

        using var response = await Joel.PostJsonAsync($"api/work-items/{_meetingId}/attachments/check", new { });

        (await ApiClient.ReadApiErrorAsync(response)).Code.ShouldBe(ApiErrorCodes.MeetingsDisabled);
    }
}
