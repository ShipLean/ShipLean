using System.Text;
using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Meetings.Record;

// add_meeting and get_meeting in SHIP (Meetings on) as Joel with a read-write token.
[TestFixture]
public class MeetingToolsTests : McpFixture
{
    private const string Started = "2026-10-19T09:10:00Z";

    protected override bool WithProbeTools => false;

    [OneTimeSetUp]
    public async Task ArrangeTwoMembersNamedPat()
    {
        await using var connection = await OpenDatabaseAsync();
        foreach (var email in new[] { "pat.one@example.test", "pat.two@example.test" })
        {
            var userId = await new AppUserBuilder().WithEmail(email).WithName(email.StartsWith("pat.one", StringComparison.Ordinal) ? "Pat One" : "Pat Two").InsertAsync(connection);
            await connection.ExecuteAsync(
                "INSERT INTO project_member (id, project_id, user_id, role) VALUES (gen_random_uuid(), @projectId, @userId, 'member')", new { projectId = SeedIds.Projects.Ship, userId });
        }
    }

    [Test]
    public async Task AddMeeting_TitleAndTimeOnly_HasNoLinks()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var reply = await CallToolAsync(token, "add_meeting", $$"""{"project":"SHIP","title":"Standup","started_at":"{{Started}}"}""");

        reply.IsToolError().ShouldBeFalse(reply.ResultText());
        var key = reply.Structured().GetProperty("key").GetString()!;
        var get = await CallToolAsync(token, "get_meeting", $$"""{"key":"{{key}}"}""");
        var meeting = get.Structured();
        meeting.GetProperty("link_count").GetInt32().ShouldBe(0);
        meeting.GetProperty("attendees").GetArrayLength().ShouldBe(0);
        meeting.GetProperty("title").GetString().ShouldBe("Standup");
    }

    [Test]
    public async Task AddMeeting_MatchesOnlyExactSingleMembers()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var reply = await CallToolAsync(token, "add_meeting", $$"""{"project":"SHIP","title":"Match","started_at":"{{Started}}","attendees":["Joel","Matt","Speaker 3"]}""");

        reply.IsToolError().ShouldBeFalse(reply.ResultText());
        var result = reply.Structured();
        result.GetProperty("matched_attendees").EnumerateArray().Select(a => a.GetString()).ShouldBe(["Joel (member: Joel Dickson)"]);
        result.GetProperty("unmatched_attendees").EnumerateArray().Select(a => a.GetString()).ShouldBe(["Matt", "Speaker 3"]);
        reply.ResultText().ShouldContain("Speaker 3");
        var get = await CallToolAsync(token, "get_meeting", $$"""{"key":"{{result.GetProperty("key").GetString()}}"}""");
        var attendees = get.Structured().GetProperty("attendees");
        attendees[0].GetProperty("member").GetString().ShouldBe("Joel Dickson");
        attendees[1].GetProperty("member").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
    }

    [Test]
    public async Task AddMeeting_NameMatchingTwoMembers_StaysText()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var reply = await CallToolAsync(token, "add_meeting", $$"""{"project":"SHIP","title":"Two Pats","started_at":"{{Started}}","attendees":["Pat"]}""");

        reply.IsToolError().ShouldBeFalse(reply.ResultText());
        reply.Structured().GetProperty("matched_attendees").GetArrayLength().ShouldBe(0);
        reply.Structured().GetProperty("unmatched_attendees")[0].GetString().ShouldBe("Pat (2 members match)");
    }

    [Test]
    public async Task AddMeeting_TranscriptNeverInHistory()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var reply = await CallToolAsync(token, "add_meeting", $$"""{"project":"SHIP","title":"Secret","started_at":"{{Started}}","transcript":"Joel: the launch code is zebra-7","summary":"Launch code zebra-7"}""");

        reply.IsToolError().ShouldBeFalse(reply.ResultText());
        await using var connection = await OpenDatabaseAsync();
        var changes = await connection.QuerySingleAsync<string>(
            "SELECT string_agg(r.changes::text, ' ') FROM revision r JOIN work_item w ON w.id = r.work_item_id WHERE w.key = @key", new { key = reply.Structured().GetProperty("key").GetString() });
        changes.ShouldContain("Secret");
        changes.ShouldNotContain("zebra-7");
        var changed = await CallToolAsync(token, "whats_changed_since", """{"project":"SHIP","since":"2019-12-31T00:00:00Z"}""");
        changed.Json().ToString().ShouldNotContain("zebra-7");
        (await connection.QuerySingleAsync<int>("SELECT count(*)::int FROM search_doc WHERE text ILIKE '%zebra-7%'")).ShouldBe(0);
    }

    [Test]
    public async Task AddMeeting_LargeTranscriptByPayload()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        var transcript = new StringBuilder().Insert(0, "Joel: a long line of talk.\n", 200 * 1024 / 27 + 1).ToString();
        var asked = await CallToolAsync(token, "create_payload_upload", """{"tool":"add_meeting","field":"transcript"}""");
        using var put = await Client.PutAsync(new Uri(asked.Structured().GetProperty("upload_url").GetString()!).AbsolutePath, new ByteArrayContent(Encoding.UTF8.GetBytes(transcript)));

        var reply = await CallToolAsync(token, "add_meeting", $$"""{"project":"SHIP","title":"Long","started_at":"{{Started}}","payload":"{{asked.Structured().GetProperty("payload").GetString()}}"}""");

        put.IsSuccessStatusCode.ShouldBeTrue();
        reply.IsToolError().ShouldBeFalse(reply.ResultText());
        var get = await CallToolAsync(token, "get_meeting", $$"""{"key":"{{reply.Structured().GetProperty("key").GetString()}}","include_transcript":true}""");
        get.Structured().GetProperty("transcript").GetString().ShouldBe(transcript);
    }

    [Test]
    public async Task AddMeeting_WhenStartedAtHasNoOffset_ShouldRefuse()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var reply = await CallToolAsync(token, "add_meeting", """{"project":"SHIP","title":"No offset","started_at":"2026-10-19T09:10:00"}""");

        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Validation);
    }

    [Test]
    public async Task AddMeeting_WhenNotAMemberAndStartedAtBad_ShouldBeNotFound()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var reply = await CallToolAsync(token, "add_meeting", """{"project":"PART","title":"x","started_at":"nonsense"}""");

        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task GetMeeting_WithoutIncludeTranscript_LeavesItOut()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        var add = await CallToolAsync(token, "add_meeting", $$"""{"project":"SHIP","title":"Quiet","started_at":"{{Started}}","transcript":"Joel: hello"}""");

        var get = await CallToolAsync(token, "get_meeting", $$"""{"key":"{{add.Structured().GetProperty("key").GetString()}}"}""");

        var meeting = get.Structured();
        meeting.GetProperty("has_transcript").GetBoolean().ShouldBeTrue();
        meeting.GetProperty("transcript").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
    }

    [Test]
    public async Task AddMeeting_WhenTitleMissing_ShouldRefuse()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var reply = await CallToolAsync(token, "add_meeting", $$"""{"project":"SHIP","title":"  ","started_at":"{{Started}}"}""");

        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Validation);
    }

    [Test]
    public async Task AddMeeting_WhenMeetingsOff_ShouldRefuseBothTools()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        await using var connection = await OpenDatabaseAsync();
        var (_, offKey) = await new MeetingBuilder(SeedIds.Projects.Pay).InsertAsync(connection);

        var add = await CallToolAsync(token, "add_meeting", $$"""{"project":"PAY","title":"Off","started_at":"{{Started}}"}""");
        var get = await CallToolAsync(token, "get_meeting", $$"""{"key":"{{offKey}}"}""");

        add.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.MeetingsDisabled);
        get.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.MeetingsDisabled);
    }

    [Test]
    public async Task GetMeeting_WhenKeyUnknown_ShouldBeNotFound()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var reply = await CallToolAsync(token, "get_meeting", """{"key":"SHIP-9999"}""");

        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.NotFound);
    }
}
