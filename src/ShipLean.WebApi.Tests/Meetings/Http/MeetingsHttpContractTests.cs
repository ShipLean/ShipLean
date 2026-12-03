using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Meetings.Http;

// POST, GET, list and PATCH answer in the pinned meeting shapes on SHIP (Meetings on, on meetings the test builds).
[TestFixture]
public class MeetingsHttpContractTests : ApiFixture
{
    private static readonly string ListUrl = $"api/projects/{SeedIds.Projects.Ship}/meetings";

    private string _key = null!;
    private string _textKey = null!;

    [OneTimeSetUp]
    public async Task ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        _key = (await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Contract meeting").WithTranscript("Spoken words").WithAttendee("Joel", SeedIds.Users.Joel).InsertAsync(connection)).Key;
        _textKey = (await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Contoso sync").WithAttendee("Zed (Contoso text)").InsertAsync(connection)).Key;
    }

    private static readonly string[] MeetingProperties =
    [
        "key", "title", "startedAt", "startedAtLabel", "startedDayLabel", "timeRangeLabel", "startedDate", "startedTime", "durationMinutes", "source", "externalId", "externalUrl", "summary", "transcript", "hasTranscript",
        "transcriptEditedAt", "transcriptEditedAtLabel", "transcriptEditedBy", "addedByName", "addedVia", "addedAtLabel", "attendees", "linkCount", "attachmentCount", "revision", "openUrl",
        "transcriptLineCount", "transcriptWordCount", "transcriptPreview",
    ];

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    [Test]
    public async Task Get_WhenSeededMeeting_ShouldAnswerTheMeetingShape()
    {
        using var response = await Api.GetAsync($"api/meetings/{_key}");

        var meeting = await ReadAsync(response);
        meeting.EnumerateObject().Select(p => p.Name).ShouldBe(MeetingProperties, ignoreOrder: true);
        meeting.GetProperty("title").GetString().ShouldBe("Contract meeting");
        meeting.GetProperty("openUrl").GetString().ShouldBe($"/p/SHIP/meetings/{_key}");
        meeting.GetProperty("transcript").ValueKind.ShouldBe(JsonValueKind.Null);
        meeting.GetProperty("hasTranscript").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task List_WhenSeededMeeting_ShouldAnswerTheListShape()
    {
        using var response = await Api.GetAsync(ListUrl);

        var list = await ReadAsync(response);
        var item = list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("key").GetString() == _key);
        item.EnumerateObject().Select(p => p.Name).ShouldBe(["key", "title", "startedAt", "startedAtLabel", "weekLabel", "summaryLine", "durationMinutes", "source", "externalId", "attendees", "linkCount", "attachmentCount"], ignoreOrder: true);
        list.EnumerateObject().Select(p => p.Name).ShouldBe(["items", "total", "textAttendees"], ignoreOrder: true);
        list.GetProperty("total").GetInt32().ShouldBe(list.GetProperty("items").GetArrayLength());
    }

    [Test]
    public async Task List_WhenAMeetingKeepsATextAttendee_ShouldOfferTheNameAndFilterByIt()
    {
        using var all = await Api.GetAsync(ListUrl);
        using var filtered = await Api.GetAsync($"{ListUrl}?attendee={Uri.EscapeDataString("zed (CONTOSO text)")}");

        var names = (await ReadAsync(all)).GetProperty("textAttendees").EnumerateArray().Select(n => n.GetString()).ToArray();
        var list = await ReadAsync(filtered);
        names.ShouldContain("Zed (Contoso text)");
        names.ShouldNotContain("Joel");
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("key").GetString()).ShouldBe([_textKey]);
        list.GetProperty("textAttendees").EnumerateArray().Select(n => n.GetString()).ShouldContain("Zed (Contoso text)");
    }

    [Test]
    public async Task Post_WhenValid_ShouldAnswerTheResultShape()
    {
        using var response = await Api.PostJsonAsync(ListUrl, new { title = "Retro", startedAt = "2026-10-19T09:10:00+00:00", attendees = new[] { "Joel" } });

        var result = await ReadAsync(response);
        result.EnumerateObject().Select(p => p.Name).ShouldBe(["meeting", "attendeeMatches"], ignoreOrder: true);
        result.GetProperty("meeting").GetProperty("title").GetString().ShouldBe("Retro");
        result.GetProperty("attendeeMatches")[0].EnumerateObject().Select(p => p.Name).ShouldBe(["name", "matched", "memberId", "memberName", "candidates"], ignoreOrder: true);
    }

    [Test]
    public async Task Patch_WhenValid_ShouldAnswerTheMeetingShape()
    {
        using var response = await Api.PatchJsonAsync($"api/meetings/{_key}", new { revision = 1, title = "Renamed" });

        var meeting = await ReadAsync(response);
        meeting.EnumerateObject().Select(p => p.Name).ShouldBe(MeetingProperties, ignoreOrder: true);
    }

    [Test]
    public async Task Get_WhenUnknownKey_ShouldReturnNotFound()
    {
        using var response = await Api.GetAsync("api/meetings/SHIP-999999");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Get_WhenKeyIsAWorkItem_ShouldReturnNotFound()
    {
        using var response = await Api.GetAsync("api/meetings/SHIP-89");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Get_WhenNotMember_ShouldReturnNotFound()
    {
        using var response = await Api.ActingAs(TestUser.Kai).GetAsync($"api/meetings/{_key}");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Patch_WhenNotMember_ShouldReturnNotFound()
    {
        using var response = await Api.ActingAs(TestUser.Kai).PatchJsonAsync($"api/meetings/{_key}", new { revision = 1 });

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task List_WhenNotMember_ShouldReturnNotFound()
    {
        using var response = await Api.ActingAs(TestUser.Kai).GetAsync(ListUrl);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Post_WhenNotMember_ShouldReturnNotFound()
    {
        using var response = await Api.ActingAs(TestUser.Kai).PostJsonAsync(ListUrl, new { title = "x", startedAt = "2026-10-19T09:10:00+00:00" });

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Post_WhenTitleMissing_ShouldReturnValidation()
    {
        using var response = await Api.PostJsonAsync(ListUrl, new { startedAt = "2026-10-19T09:10:00+00:00" });

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe("title");
    }

    [Test]
    public async Task Post_WhenStartTimeMissing_ShouldReturnValidation()
    {
        using var response = await Api.PostJsonAsync(ListUrl, new { title = "No start" });

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe("startedAt");
    }
}
