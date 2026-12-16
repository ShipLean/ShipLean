using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Meetings;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Meetings.Record;

// SHIP-2421: a meeting's source is plaud, scribeworks or other, and a Plaud or ScribeWorks meeting with an external ID links to the recording,
// as Joel in SHIP (Meetings on). The host knows a ScribeWorks server with a path prefix, so its links keep the prefix.
// The tests share one database, so each uses external IDs of its own.
[TestFixture]
public class MeetingSourceTests : McpFixture
{
    private const string Started = "2026-10-19T09:10:00Z";

    protected override bool WithProbeTools => false;

    protected override IReadOnlyDictionary<string, string?> HostSettings => new Dictionary<string, string?>
    {
        ["SHIPLEAN_SCRIBEWORKS_URL"] = "https://scribeworks.example.com/sw/",
    };

    private async Task<McpReply> CallAsync(string tool, object arguments)
        => await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), tool, JsonSerializer.Serialize(arguments));

    private async Task<string> InsertAsync(MeetingSource source, string externalId)
    {
        await using var connection = await OpenDatabaseAsync();
        return (await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle($"From {externalId}").WithSource(source).WithExternalId(externalId).InsertAsync(connection)).Key;
    }

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private IEnumerable<object> ProvidersSet()
        => Recorder.Events.Where(e => e.Name == UsageEventNames.MeetingSourceSet).Select(e => e.Properties[UsageProps.Provider]);

    [Test]
    public async Task AddMeeting_WhenTheSourceIsPlaudInAnyCaseWithAFileId_ShouldStorePlaudAndLinkTheRecording()
    {
        Recorder.Clear();

        var added = await CallAsync("add_meeting", new { project = "SHIP", title = "From Plaud", started_at = Started, source = " Plaud ", external_id = "f_01a2source0001" });

        added.IsToolError().ShouldBeFalse(added.ResultText());
        var get = await CallAsync("get_meeting", new { key = added.Structured().GetProperty("key").GetString() });
        var meeting = get.Structured();
        meeting.GetProperty("source").GetString().ShouldBe("plaud");
        meeting.GetProperty("external_url").GetString().ShouldBe("https://web.plaud.ai/file/01a2source0001");
        ProvidersSet().ShouldBe(["plaud"]);
    }

    [Test]
    public async Task AddMeeting_WhenTheSourceIsScribeWorksInAnyCaseWithARecordingId_ShouldStoreScribeWorksAndLinkTheRecording()
    {
        Recorder.Clear();

        var added = await CallAsync("add_meeting", new { project = "SHIP", title = "From ScribeWorks", started_at = Started, source = "ScribeWorks", external_id = "20923e06-930b-4d5a-a734-02f59c1672d0" });

        added.IsToolError().ShouldBeFalse(added.ResultText());
        var meeting = (await CallAsync("get_meeting", new { key = added.Structured().GetProperty("key").GetString() })).Structured();
        meeting.GetProperty("source").GetString().ShouldBe("scribeworks");
        meeting.GetProperty("external_url").GetString().ShouldBe("https://scribeworks.example.com/sw/recordings/20923e06-930b-4d5a-a734-02f59c1672d0");
        ProvidersSet().ShouldBe(["scribeworks"]);
    }

    [Test]
    public async Task AddMeeting_WhenTheSourceIsNotAKnownTool_ShouldRefuseNamingTheValues()
    {
        var reply = await CallAsync("add_meeting", new { project = "SHIP", title = "From Zoom", started_at = Started, source = "Zoom" });

        var error = reply.Structured().GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Validation);
        error.GetProperty("message").GetString().ShouldBe("The source must be plaud, scribeworks or other, not Zoom.");
    }

    [Test]
    public async Task GetMeeting_WhenTheSourceHasNoDeepLink_ShouldLeaveTheUrlOut()
    {
        var key = await InsertAsync(MeetingSource.Other, "ext-other-tool");

        var meeting = (await CallAsync("get_meeting", new { key })).Structured();

        meeting.GetProperty("source").GetString().ShouldBe("other");
        meeting.GetProperty("external_url").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task UpdateMeeting_WhenTheSourceBecomesPlaud_ShouldLinkTheExistingExternalId()
    {
        var key = await InsertAsync(MeetingSource.Other, "f_01a2source0002");
        Recorder.Clear();

        var reply = await CallAsync("update_meeting", new { key, source = "plaud" });

        reply.IsToolError().ShouldBeFalse(reply.ResultText());
        var meeting = (await CallAsync("get_meeting", new { key })).Structured();
        meeting.GetProperty("external_url").GetString().ShouldBe("https://web.plaud.ai/file/01a2source0002");
        ProvidersSet().ShouldBe(["plaud"]);
    }

    [Test]
    public async Task UpdateMeeting_WhenTheSourceIsNotAKnownTool_ShouldRefuseAndKeepIt()
    {
        var key = await InsertAsync(MeetingSource.Plaud, "f_01a2source0003");

        var reply = await CallAsync("update_meeting", new { key, source = "Teams" });

        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.Validation);
        (await CallAsync("get_meeting", new { key })).Structured().GetProperty("source").GetString().ShouldBe("plaud");
    }
}
