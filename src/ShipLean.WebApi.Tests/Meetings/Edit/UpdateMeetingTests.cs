using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport.Usage;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Meetings.Edit;

// update_meeting and list_meetings over MCP, as Joel, against SHIP (Meetings on). Each test adds its own meeting.
[TestFixture]
public class UpdateMeetingTests : McpFixture
{
    private static readonly DateTimeOffset Day = new(2031, 3, 3, 9, 0, 0, TimeSpan.Zero);

    private const string OldWords = "The budget is 4,200 euros";

    protected override bool WithProbeTools => false;

    protected override TestUser SignedInAs => TestUser.Joel;

    private async Task<(Guid Id, string Key)> AddMeetingAsync(string title, string? transcript = null, string? attendee = null)
    {
        await using var connection = await OpenDatabaseAsync();
        var builder = new MeetingBuilder(SeedIds.Projects.Ship).WithTitle(title);
        if (transcript is not null)
        {
            builder.WithTranscript(transcript);
        }

        if (attendee is not null)
        {
            builder.WithAttendee(attendee);
        }

        return await builder.InsertAsync(connection);
    }

    private async Task<McpReply> UpdateAsync(object arguments)
        => await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "update_meeting", JsonSerializer.Serialize(arguments));

    [Test]
    public async Task UpdateMeeting_TranscriptOverwrite_LeavesNoOldText()
    {
        var (id, key) = await AddMeetingAsync("Redact me", OldWords);

        var reply = await UpdateAsync(new { key, transcript = "Redacted", summary = "Short" });

        reply.IsToolError().ShouldBeFalse(reply.ResultText());
        reply.Structured().GetProperty("transcript_replaced").GetBoolean().ShouldBeTrue();
        reply.ResultText().ShouldContain("Transcript replaced. The old text is gone for good.");
        await using var connection = await OpenDatabaseAsync();
        var inRevisions = await connection.ExecuteScalarAsync<int>("SELECT count(*)::int FROM revision WHERE changes::text LIKE '%budget%' OR changes::text LIKE '%Redacted%' OR changes::text LIKE '%Short%'");
        var inSearch = await connection.ExecuteScalarAsync<int>("SELECT count(*)::int FROM search_doc s WHERE s::text LIKE '%budget%' OR s::text LIKE '%Redacted%'");
        var changes = await connection.QuerySingleAsync<string>("SELECT changes::text FROM revision WHERE work_item_id = @id ORDER BY rev DESC LIMIT 1", new { id });
        var editedAt = await connection.ExecuteScalarAsync<bool>("SELECT transcript_edited_at IS NOT NULL AND transcript_edited_by IS NOT NULL FROM meeting WHERE work_item_id = @id", new { id });
        var stored = await connection.QuerySingleAsync<string>("SELECT transcript FROM meeting WHERE work_item_id = @id", new { id });
        inRevisions.ShouldBe(0);
        inSearch.ShouldBe(0);
        editedAt.ShouldBeTrue();
        using var parsed = JsonDocument.Parse(changes);
        parsed.RootElement.EnumerateArray().Select(c => (c.GetProperty("field").GetString(), c.GetProperty("toLabel").GetString())).ShouldBe([("transcript", "edited"), ("summary", "edited")]);
        stored.ShouldBe("Redacted");
        var get = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "get_meeting", JsonSerializer.Serialize(new { key, include_transcript = true }));
        get.IsToolError().ShouldBeFalse(get.ResultText());
        get.Structured().GetProperty("transcript").GetString().ShouldBe("Redacted");
        get.Structured().GetProperty("summary").GetString().ShouldBe("Short");
        get.ResultText().ShouldNotContain("budget");
    }

    [Test]
    public async Task UpdateMeeting_WhenTextOrAttendeeChanges_ShouldEmitTheSecondEvents()
    {
        var recorder = (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();
        var (_, key) = await AddMeetingAsync("Events", "Old", "Speaker 1");
        recorder.Clear();

        (await UpdateAsync(new { key, summary = "New summary" })).IsToolError().ShouldBeFalse();
        (await UpdateAsync(new { key, attendees = new[] { new { position = 1, member_id = SeedIds.Users.Priya } } })).IsToolError().ShouldBeFalse();
        (await UpdateAsync(new { key, duration_minutes = 30 })).IsToolError().ShouldBeFalse();

        recorder.Events.Select(e => e.Name).Where(n => n != UsageEventNames.MeetingUpdated)
            .ShouldBe([UsageEventNames.MeetingTranscriptEdited, UsageEventNames.MeetingAttendeeResolved]);
    }

    [Test]
    public async Task UpdateMeeting_WhenAttendeeBecomesMemberAndTextAgain_ShouldRecordEachInHistory()
    {
        var (id, key) = await AddMeetingAsync("History me", attendee: "P. Shah (guest)");
        await using var connection = await OpenDatabaseAsync();

        (await UpdateAsync(new { key, attendees = new[] { new { position = 1, member_id = SeedIds.Users.Priya } } })).IsToolError().ShouldBeFalse();
        (await UpdateAsync(new { key, attendees = new[] { new { position = 1, member_id = (Guid?)null } } })).IsToolError().ShouldBeFalse();

        var history = (await connection.QueryAsync<(string Changes, int Rev)>("SELECT changes::text, rev FROM revision WHERE work_item_id = @id AND rev > 1 ORDER BY rev", new { id })).ToList();
        history.Count.ShouldBe(2);
        var first = JsonDocument.Parse(history[0].Changes).RootElement[0];
        var second = JsonDocument.Parse(history[1].Changes).RootElement[0];
        (first.GetProperty("field").GetString(), first.GetProperty("fromLabel").GetString(), first.GetProperty("toLabel").GetString())
            .ShouldBe(("Attendee 1", "P. Shah (guest)", "Priya Shah (member)"));
        (second.GetProperty("fromLabel").GetString(), second.GetProperty("toLabel").GetString()).ShouldBe(("Priya Shah (member)", "P. Shah (guest)"));
    }

    [Test]
    public async Task UpdateMeeting_WhenNothingEffectivelyChanges_ShouldKeepTheRevision()
    {
        var (id, key) = await AddMeetingAsync("Noop me", attendee: "Speaker 1");
        await using var connection = await OpenDatabaseAsync();
        (await UpdateAsync(new { key, attendees = new[] { new { position = 1, member_id = SeedIds.Users.Priya } } })).IsToolError().ShouldBeFalse();
        var revision = await connection.QuerySingleAsync<int>("SELECT revision FROM work_item WHERE id = @id", new { id });
        var changedAt = await connection.QuerySingleAsync<DateTimeOffset>("SELECT changed_at FROM work_item WHERE id = @id", new { id });

        var reply = await UpdateAsync(new { key, attendees = new[] { new { position = 1, member_id = SeedIds.Users.Priya } } });

        reply.IsToolError().ShouldBeFalse(reply.ResultText());
        (await connection.QuerySingleAsync<int>("SELECT revision FROM work_item WHERE id = @id", new { id })).ShouldBe(revision);
        (await connection.QuerySingleAsync<DateTimeOffset>("SELECT changed_at FROM work_item WHERE id = @id", new { id })).ShouldBe(changedAt);
    }

    [Test]
    public async Task UpdateMeeting_AttendeeToMemberAndBack()
    {
        var (id, key) = await AddMeetingAsync("Resolve me", attendee: "Speaker 1");
        await using var connection = await OpenDatabaseAsync();

        var toMember = await UpdateAsync(new { key, attendees = new[] { new { position = 1, member_id = SeedIds.Users.Priya } } });
        var member = await connection.QuerySingleAsync<StoredAttendee>("SELECT user_id AS UserId, name_text AS Name FROM meeting_attendee WHERE work_item_id = @id", new { id });
        var toText = await UpdateAsync(new { key, attendees = new[] { new { position = 1, member_id = (Guid?)null } } });
        var text = await connection.QuerySingleAsync<StoredAttendee>("SELECT user_id AS UserId, name_text AS Name FROM meeting_attendee WHERE work_item_id = @id", new { id });

        toMember.IsToolError().ShouldBeFalse(toMember.ResultText());
        toText.IsToolError().ShouldBeFalse(toText.ResultText());
        member.ShouldBe(new StoredAttendee(SeedIds.Users.Priya, "Speaker 1"));
        text.ShouldBe(new StoredAttendee(null, "Speaker 1"));
    }

    [Test]
    public async Task UpdateMeeting_WhenRevisionIsStale_ShouldRefuseWithConflict()
    {
        var (_, key) = await AddMeetingAsync("Stale");
        (await UpdateAsync(new { key, title = "First" })).IsToolError().ShouldBeFalse();

        var reply = await UpdateAsync(new { key, title = "Second", revision = 1 });

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Conflict);
    }

    [Test]
    public async Task UpdateMeeting_WhenMemberIsOutsideTheProject_ShouldRefuseWithValidation()
    {
        var (_, key) = await AddMeetingAsync("Outsider", attendee: "Guest");
        await using var connection = await OpenDatabaseAsync();
        var outsider = await connection.QueryFirstAsync<Guid>(
            "SELECT id FROM app_user WHERE id NOT IN (SELECT user_id FROM project_member WHERE project_id = @project AND archived_at IS NULL)", new { project = SeedIds.Projects.Ship });

        var reply = await UpdateAsync(new { key, attendees = new[] { new { position = 1, member_id = outsider } } });

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Validation);
    }

    [Test]
    public async Task MeetingTools_WhenMeetingsAreOff_ShouldRefuseWithMeetingsDisabled()
    {
        var (_, key) = await AddMeetingAsync("Off");
        await using var connection = await OpenDatabaseAsync();
        await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Ship, false);
        try
        {
            var update = await UpdateAsync(new { key, title = "Nope" });
            var list = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "list_meetings", """{"project":"SHIP"}""");

            update.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.MeetingsDisabled);
            list.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.MeetingsDisabled);
        }
        finally
        {
            await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Ship, true);
        }
    }

    [Test]
    public async Task UpdateMeeting_WhenMeetingsAreOffAndKeyIsNotAMeeting_ShouldAnswerNotFound()
    {
        await using var connection = await OpenDatabaseAsync();
        var story = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("story").InsertAsync(connection);
        var storyKey = await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @story", new { story });
        await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Ship, false);
        try
        {
            var reply = await UpdateAsync(new { key = storyKey, title = "Nope" });

            reply.IsToolError().ShouldBeTrue();
            reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.NotFound);
        }
        finally
        {
            await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Ship, true);
        }
    }

    [Test]
    public async Task ListMeetingsTool_FiltersLikeTheEndpoint()
    {
        var day = Day;
        await using var connection = await OpenDatabaseAsync();
        var feature = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").InsertAsync(connection);
        var early = (await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Zebra roadmap review").StartedAt(day).WithAttendee("Zoltan Quux").InsertAsync(connection)).Key;
        var middle = (await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Other talk").StartedAt(day.AddDays(2)).LinkedTo(feature).WithAttendee("Speaker 9").InsertAsync(connection)).Key;
        var late = (await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Late talk").StartedAt(day.AddDays(4)).WithAttendee("Speaker 8").InsertAsync(connection)).Key;
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        async Task<string[]> KeysAsync(object arguments)
        {
            var reply = await CallToolAsync(token, "list_meetings", JsonSerializer.Serialize(arguments));
            reply.IsToolError().ShouldBeFalse(reply.ResultText());
            var meetings = reply.Structured().GetProperty("meetings").EnumerateArray().Select(m => m.GetProperty("key").GetString()!).ToArray();
            reply.Structured().GetProperty("total").GetInt32().ShouldBe(meetings.Length);
            return meetings;
        }

        (await KeysAsync(new { project = "SHIP", words = "zebra ROADMAP" })).ShouldBe([early]);
        (await KeysAsync(new { project = "SHIP", from = day.AddDays(1), to = day.AddDays(3) })).ShouldBe([middle]);
        (await KeysAsync(new { project = "SHIP", from = day.AddDays(1) })).ShouldBe([late, middle]);
        (await KeysAsync(new { project = "SHIP", attendee = "ZOLTAN quux" })).ShouldBe([early]);
        (await KeysAsync(new { project = "SHIP", unlinked = true, from = day })).ShouldBe([late, early]);
    }

    private sealed record StoredAttendee(Guid? UserId, string Name);
}
