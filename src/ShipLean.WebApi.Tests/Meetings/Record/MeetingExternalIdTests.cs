using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Meetings.Record;

// SHIP-2418: a meeting's external ID over add_meeting, get_meeting, list_meetings and update_meeting, as Joel in SHIP (Meetings on).
// The tests share one database, so each uses external IDs of its own.
[TestFixture]
public class MeetingExternalIdTests : McpFixture
{
    private const string Started = "2026-10-19T09:10:00Z";

    protected override bool WithProbeTools => false;

    private async Task<McpReply> CallAsync(string tool, object arguments)
        => await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), tool, JsonSerializer.Serialize(arguments));

    private Task<McpReply> AddAsync(string title, string externalId)
        => CallAsync("add_meeting", new { project = "SHIP", title, started_at = Started, external_id = externalId });

    private async Task<string> InsertAsync(Guid projectId, string externalId, bool removed = false)
    {
        await using var connection = await OpenDatabaseAsync();
        var builder = new MeetingBuilder(projectId).WithTitle($"Has {externalId}").WithExternalId(externalId);
        if (removed)
        {
            builder.Removed();
        }

        return (await builder.InsertAsync(connection)).Key;
    }

    private async Task<string?> StoredAsync(string key)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<string?>(
            "SELECT m.external_id FROM meeting m JOIN work_item w ON w.id = m.work_item_id WHERE w.key = @key", new { key });
    }

    [Test]
    public async Task AddMeeting_WhenGivenAnExternalId_ShouldReturnItFromGetAndFindItInTheList()
    {
        var added = await CallAsync("add_meeting", new { project = "SHIP", title = "Imported", started_at = Started, external_id = "  ext-found " });

        added.IsToolError().ShouldBeFalse(added.ResultText());
        var key = added.Structured().GetProperty("key").GetString()!;
        var get = await CallAsync("get_meeting", new { key });
        get.Structured().GetProperty("external_id").GetString().ShouldBe("ext-found");
        var list = await CallAsync("list_meetings", new { project = "SHIP", external_id = "ext-found" });
        list.IsToolError().ShouldBeFalse(list.ResultText());
        var meetings = list.Structured().GetProperty("meetings");
        meetings.EnumerateArray().Select(m => m.GetProperty("key").GetString()).ShouldBe([key]);
        meetings[0].GetProperty("external_id").GetString().ShouldBe("ext-found");
    }

    [Test]
    public async Task AddMeeting_WhenAnotherMeetingHasTheExternalId_ShouldRefuseNamingItAndTrackTheRefusal()
    {
        var recorder = (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();
        var existing = await InsertAsync(SeedIds.Projects.Ship, "ext-taken");
        recorder.Clear();

        var reply = await AddAsync("Imported twice", "ext-taken");

        var error = reply.Structured().GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe(ApiErrorCodes.ExternalIdTaken);
        error.GetProperty("message").GetString().ShouldBe($"{existing} already has the external ID ext-taken.");
        recorder.Events.Select(e => e.Name).ShouldContain(UsageEventNames.MeetingDuplicateRefused);
        await using var connection = await OpenDatabaseAsync();
        (await connection.QuerySingleAsync<int>("SELECT count(*)::int FROM work_item WHERE title = 'Imported twice'")).ShouldBe(0);
    }

    [Test]
    public async Task AddMeeting_WhenOnlyARemovedMeetingHasTheExternalId_ShouldAdd()
    {
        await InsertAsync(SeedIds.Projects.Ship, "ext-removed", removed: true);

        var reply = await AddAsync("Imported again", "ext-removed");

        reply.IsToolError().ShouldBeFalse(reply.ResultText());
    }

    [Test]
    public async Task AddMeeting_WhenAMeetingInAnotherProjectHasTheExternalId_ShouldAdd()
    {
        await InsertAsync(SeedIds.Projects.Pay, "ext-elsewhere");

        var reply = await AddAsync("Same recording, other project", "ext-elsewhere");

        reply.IsToolError().ShouldBeFalse(reply.ResultText());
    }

    [Test]
    public async Task AddMeeting_WhenTheExternalIdIsTooLong_ShouldRefuse()
    {
        var reply = await AddAsync("Long ID", new string('x', 256));

        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Validation);
    }

    [Test]
    public async Task UpdateMeeting_WhenAnotherMeetingHasTheExternalId_ShouldRefuseAndKeepTheOldOne()
    {
        var owner = await InsertAsync(SeedIds.Projects.Ship, "ext-owner");
        var other = await InsertAsync(SeedIds.Projects.Ship, "ext-other");

        var reply = await CallAsync("update_meeting", new { key = other, external_id = "ext-owner" });

        var error = reply.Structured().GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe(ApiErrorCodes.ExternalIdTaken);
        error.GetProperty("message").GetString().ShouldBe($"{owner} already has the external ID ext-owner.");
        (await StoredAsync(other)).ShouldBe("ext-other");
    }

    [Test]
    public async Task UpdateMeeting_WhenTheExternalIdIsSetThenBlank_ShouldStoreItTrimmedThenClearIt()
    {
        var key = await InsertAsync(SeedIds.Projects.Ship, "ext-before");

        var set = await CallAsync("update_meeting", new { key, external_id = " ext-after " });
        var stored = await StoredAsync(key);
        var cleared = await CallAsync("update_meeting", new { key, external_id = "" });

        set.IsToolError().ShouldBeFalse(set.ResultText());
        stored.ShouldBe("ext-after");
        cleared.IsToolError().ShouldBeFalse(cleared.ResultText());
        (await StoredAsync(key)).ShouldBeNull();
    }

    [Test]
    public async Task UpdateMeeting_WhenTheExternalIdIsLeftOut_ShouldKeepIt()
    {
        var key = await InsertAsync(SeedIds.Projects.Ship, "ext-kept");

        var reply = await CallAsync("update_meeting", new { key, title = "Renamed" });

        reply.IsToolError().ShouldBeFalse(reply.ResultText());
        (await StoredAsync(key)).ShouldBe("ext-kept");
    }
}
