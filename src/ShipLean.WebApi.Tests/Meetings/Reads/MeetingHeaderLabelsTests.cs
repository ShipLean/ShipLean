using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Core;
using ShipLean.Application.Features.Meetings;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Identity;

namespace ShipLean.WebApi.Tests.Meetings.Reads;

// The header's server-made labels on MeetingDto (day with year, time range, added by/via/when, transcript edited when) in the viewer's zone.
[TestFixture]
public class MeetingHeaderLabelsTests : ApiFixture
{
    private static readonly TimeZoneInfo Bangkok = TimeZoneInfo.CreateCustomTimeZone("Test+07", TimeSpan.FromHours(7), "Test", "Test");
    private static readonly DateTimeOffset LateNight = new(2026, 12, 31, 20, 30, 0, TimeSpan.Zero);

    private string _agent = null!;
    private string _person = null!;

    [OneTimeSetUp]
    public async Task ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        var agent = await new MeetingBuilder(SeedIds.Projects.Arch).WithTitle("Header agent").StartedAt(LateNight).WithDuration(45).InsertAsync(connection);
        _agent = agent.Key;
        await connection.ExecuteAsync("UPDATE revision SET agent_name = 'Claude Code (claude.ai)' WHERE work_item_id = @id AND rev = 1", new { id = agent.Id });
        await connection.ExecuteAsync(
            "UPDATE meeting SET transcript = 'x', transcript_edited_at = @at, transcript_edited_by = @by WHERE work_item_id = @id",
            new { id = agent.Id, at = LateNight.AddHours(2), by = SeedIds.Users.Priya });
        var person = await new MeetingBuilder(SeedIds.Projects.Arch).WithTitle("Header person").StartedAt(LateNight).InsertAsync(connection);
        _person = person.Key;
        await connection.ExecuteAsync("UPDATE work_item SET created_by = @by WHERE id = @id", new { id = person.Id, by = SeedIds.Users.Priya });
    }

    private Task<ShipLean.Contracts.Meetings.MeetingDto> GetAsync(string key, TimeZoneInfo zone)
        => ActivatorUtilities.CreateInstance<MeetingStore>(Host.Services, new FixedViewerZone(zone)).GetAsync(key, false, CancellationToken.None);

    [Test]
    public async Task Get_WhenViewerZoneIsAhead_ShouldLabelTheDayWithItsYearAndTheRangeInThatZone()
    {
        var meeting = await GetAsync(_agent, Bangkok);

        (meeting.StartedDayLabel, meeting.TimeRangeLabel).ShouldBe(("Fri 1 Jan 2027", "03:30–04:15"));
    }

    [Test]
    public async Task Get_WhenViewerZoneIsUtc_ShouldKeepTheSameMeetingOnItsUtcDay()
    {
        var meeting = await GetAsync(_agent, TimeZoneInfo.Utc);

        (meeting.StartedDayLabel, meeting.TimeRangeLabel).ShouldBe(("Thu 31 Dec 2026", "20:30–21:15"));
    }

    [Test]
    public async Task Get_WhenThereIsNoDuration_ShouldLabelTheStartAlone()
    {
        var meeting = await GetAsync(_person, TimeZoneInfo.Utc);

        meeting.TimeRangeLabel.ShouldBe("20:30");
    }

    [Test]
    public async Task Get_WhenAnAgentAddedIt_ShouldNameTheAgentAndTheTool()
    {
        var meeting = await GetAsync(_agent, TimeZoneInfo.Utc);

        (meeting.AddedByName, meeting.AddedVia).ShouldBe(("Claude Code (claude.ai)", "add_meeting"));
        meeting.AddedAtLabel.ShouldBe(DisplayDate.DayTime(LateNight, TimeZoneInfo.Utc));
    }

    [Test]
    public async Task Get_WhenAPersonAddedIt_ShouldNameThemWithNoTool()
    {
        var meeting = await GetAsync(_person, TimeZoneInfo.Utc);

        (meeting.AddedByName, meeting.AddedVia).ShouldBe(("Priya Shah", null));
    }

    [Test]
    public async Task Get_WhenTheTranscriptWasEdited_ShouldLabelWhenInTheViewerZone()
    {
        var meeting = await GetAsync(_agent, Bangkok);

        (meeting.TranscriptEditedBy, meeting.TranscriptEditedAtLabel).ShouldBe(("Priya Shah", "Fri 1 Jan, 05:30"));
    }

    [Test]
    public async Task Get_WhenTheTranscriptWasNeverEdited_ShouldHaveNoEditedLabel()
    {
        var meeting = await GetAsync(_person, TimeZoneInfo.Utc);

        meeting.TranscriptEditedAtLabel.ShouldBeNull();
    }
}
