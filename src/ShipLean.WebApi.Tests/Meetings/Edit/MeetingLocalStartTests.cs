using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.Meetings;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Meetings;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Identity;

namespace ShipLean.WebApi.Tests.Meetings.Edit;

// The start of a meeting sent as a local date and time (what the header's Edit details dialog holds, with no Date object in the browser),
// read in the viewer's zone. startedAt keeps working, and the read returns the same date and time back.
[TestFixture]
public class MeetingLocalStartTests : ApiFixture
{
    private static readonly TimeZoneInfo Bangkok = TimeZoneInfo.CreateCustomTimeZone("Test+07", TimeSpan.FromHours(7), "Test", "Test");
    private static readonly DateTimeOffset Day = new(2031, 3, 3, 9, 0, 0, TimeSpan.Zero);

    private MeetingStore StoreIn(TimeZoneInfo zone) => ActivatorUtilities.CreateInstance<MeetingStore>(Host.Services, new FixedViewerZone(zone));

    private async Task<string> AddAsync(string title)
    {
        await using var connection = await OpenDatabaseAsync();
        return (await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle(title).StartedAt(Day).InsertAsync(connection)).Key;
    }

    private static UpdateMeetingRequest Request(string? date, string? time, DateTimeOffset? startedAt = null)
        => new(1, null, startedAt, null, null, null, null, null, date, time);

    [Test]
    public async Task Update_WhenTheStartIsALocalDateAndTime_ShouldStoreItAsTheInstantInTheViewerZone()
    {
        var key = await AddAsync("Local start bangkok");

        var meeting = await StoreIn(Bangkok).UpdateAsync(key, Request("2031-03-04", "01:15"));

        meeting.StartedAt.ShouldBe(Day.AddHours(9).AddMinutes(15));
        (meeting.StartedDate, meeting.StartedTime).ShouldBe(("2031-03-04", "01:15"));
    }

    [Test]
    public async Task Update_WhenTheSourceIsBlank_ShouldClearIt()
    {
        string key;
        await using (var connection = await OpenDatabaseAsync())
        {
            key = (await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Source cleared").WithSource(MeetingSource.Other).StartedAt(Day).InsertAsync(connection)).Key;
        }

        var meeting = await StoreIn(TimeZoneInfo.Utc).UpdateAsync(key, new UpdateMeetingRequest(1, null, null, null, "  ", null, null, null, null, null));

        meeting.Source.ShouldBeNull();
        meeting.Revision.ShouldBe(2);
    }

    [Test]
    public async Task Update_WhenTheSourceIsNull_ShouldKeepIt()
    {
        string key;
        await using (var connection = await OpenDatabaseAsync())
        {
            key = (await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Source kept").WithSource(MeetingSource.Plaud).StartedAt(Day).InsertAsync(connection)).Key;
        }

        var meeting = await StoreIn(TimeZoneInfo.Utc).UpdateAsync(key, new UpdateMeetingRequest(1, "Source kept, renamed", null, null, null, null, null, null, null, null));

        meeting.Source.ShouldBe(MeetingSource.Plaud);
    }

    [Test]
    public async Task Get_WhenTheViewerZoneIsUtc_ShouldReturnTheStartAsDateAndTime()
    {
        var key = await AddAsync("Local start read");

        var meeting = await StoreIn(TimeZoneInfo.Utc).GetAsync(key, false, CancellationToken.None);

        (meeting.StartedDate, meeting.StartedTime).ShouldBe(("2031-03-03", "09:00"));
    }

    [Test]
    public async Task Update_WhenStartedAtIsSent_ShouldStillSetTheInstant()
    {
        var key = await AddAsync("Instant start");
        var instant = Day.AddDays(2).AddHours(1);

        var meeting = await StoreIn(Bangkok).UpdateAsync(key, Request(null, null, instant));

        meeting.StartedAt.ShouldBe(instant);
    }

    [TestCase("2031-03-04", null, "startedLocalTime")]
    [TestCase(null, "10:00", "startedLocalDate")]
    [TestCase("4 March", "10:00", "startedLocalDate")]
    [TestCase("2031-03-04", "10am", "startedLocalTime")]
    public async Task Update_WhenTheLocalStartIsIncompleteOrMalformed_ShouldRefuseAndNameTheField(string? date, string? time, string field)
    {
        var key = await AddAsync($"Bad local start {date}{time}");

        var thrown = await Should.ThrowAsync<ApiException>(() => StoreIn(Bangkok).UpdateAsync(key, Request(date, time)));

        thrown.Field.ShouldBe(field);
    }

    [Test]
    public async Task Update_WhenBothAnInstantAndALocalStartAreSent_ShouldRefuse()
    {
        var key = await AddAsync("Both starts");

        await Should.ThrowAsync<ApiException>(() => StoreIn(Bangkok).UpdateAsync(key, Request("2031-03-04", "10:00", Day)));
    }

    [Test]
    public async Task Patch_WhenTheLocalStartIsSentOverRest_ShouldChangeTheStartAndLeaveOtherFields()
    {
        var key = await AddAsync("Rest local start");

        using var response = await Api.PatchJsonAsync($"api/meetings/{key}", new { revision = 1, startedLocalDate = "2031-03-04", startedLocalTime = "07:45" });

        response.EnsureSuccessStatusCode();
        await using var connection = await OpenDatabaseAsync();
        var title = await connection.ExecuteScalarAsync<string>("SELECT title FROM work_item WHERE key = @key", new { key });
        title.ShouldBe("Rest local start");
    }

    [TestCase("2031-03-04", null, "startedLocalTime", "The start time must be a time as HH:mm.")]
    [TestCase(null, "10:00", "startedLocalDate", "The start date must be a day as yyyy-MM-dd.")]
    [TestCase("4 March", "10:00", "startedLocalDate", "The start date must be a day as yyyy-MM-dd.")]
    [TestCase("2031-03-04", "10am", "startedLocalTime", "The start time must be a time as HH:mm.")]
    public async Task Patch_WhenTheLocalStartIsIncompleteOrMalformed_ShouldReturnValidationNamingTheField(string? date, string? time, string field, string message)
    {
        var key = await AddAsync($"Rest bad local start {date}{time}");

        using var response = await Api.PatchJsonAsync($"api/meetings/{key}", new { revision = 1, startedLocalDate = date, startedLocalTime = time });

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe(field);
        error.Error.ShouldBe(message);
    }

    [Test]
    public async Task Patch_WhenBothAnInstantAndALocalStartAreSent_ShouldReturnValidationNamingTheField()
    {
        var key = await AddAsync("Rest both starts");

        using var response = await Api.PatchJsonAsync($"api/meetings/{key}", new { revision = 1, startedAt = Day, startedLocalDate = "2031-03-04", startedLocalTime = "10:00" });

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe("startedLocalDate");
        error.Error.ShouldBe("Send the start as startedAt, or as startedLocalDate with startedLocalTime, not both.");
    }
}
