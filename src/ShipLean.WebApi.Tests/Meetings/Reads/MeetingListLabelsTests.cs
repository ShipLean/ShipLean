using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using ShipLean.Application.Features.Meetings;
using ShipLean.Contracts.Meetings;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Identity;

namespace ShipLean.WebApi.Tests.Meetings.Reads;

// The list's server-made labels (week heading, summary line, length, source) in the viewer's zone, on a frozen clock.
[TestFixture]
public class MeetingListLabelsTests : ApiFixture
{
    // Wed 2 Dec 2026 in UTC and in the +07 viewer zone: the week of 30 Nov.
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo Bangkok = TimeZoneInfo.CreateCustomTimeZone("Test+07", TimeSpan.FromHours(7), "Test", "Test");

    private static readonly DateTimeOffset SundayNight = new(2026, 11, 29, 20, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset LastWeek = new(2026, 11, 24, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset LastYear = new(2025, 12, 31, 9, 0, 0, TimeSpan.Zero);

    private static readonly string LongLine = new('x', 200);

    [OneTimeSetUp]
    public async Task ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        // Sun 29 Nov 20:00 UTC is Mon 30 Nov 03:00 in +07, so it belongs to the current week there but not in UTC.
        await new MeetingBuilder(SeedIds.Projects.Arch).WithTitle("Labels zone edge").StartedAt(SundayNight)
            .WithSummary("\n  \nFirst line here\nSecond line").WithDuration(30).WithSource(MeetingSource.Other).InsertAsync(connection);
        await new MeetingBuilder(SeedIds.Projects.Arch).WithTitle("Labels last week").StartedAt(LastWeek)
            .WithSummary(LongLine).InsertAsync(connection);
        await new MeetingBuilder(SeedIds.Projects.Arch).WithTitle("Labels old").StartedAt(LastYear).InsertAsync(connection);
    }

    private async Task<IReadOnlyDictionary<string, MeetingListItemDto>> ListAsync(TimeZoneInfo zone)
    {
        var store = ActivatorUtilities.CreateInstance<MeetingStore>(Host.Services, new FixedViewerZone(zone), (TimeProvider)new FakeTimeProvider(Now));
        var list = await store.ListAsync(SeedIds.Projects.Arch, new MeetingFilter(null, null, null, false, "Labels"), CancellationToken.None);
        return list.Items.ToDictionary(i => i.Title);
    }

    [Test]
    public async Task List_WhenViewerZoneIsAhead_ShouldHeadTheCurrentWeekWithThisWeek()
    {
        var items = await ListAsync(Bangkok);

        items["Labels zone edge"].WeekLabel.ShouldBe("This week · 30 Nov – 6 Dec");
        items["Labels last week"].WeekLabel.ShouldBe("23–29 Nov");
    }

    [Test]
    public async Task List_WhenViewerZoneIsUtc_ShouldPutTheSameMeetingInThePreviousWeek()
    {
        var items = await ListAsync(TimeZoneInfo.Utc);

        items["Labels zone edge"].WeekLabel.ShouldBe("23–29 Nov");
    }

    [Test]
    public async Task List_WhenWeekIsInAnEarlierYear_ShouldNameTheYear()
    {
        var items = await ListAsync(TimeZoneInfo.Utc);

        items["Labels old"].WeekLabel.ShouldBe("29 Dec 2025 – 4 Jan 2026");
    }

    [Test]
    public async Task List_WhenSummaryHasSeveralLines_ShouldGiveTheFirstNonBlankLine()
    {
        var items = await ListAsync(TimeZoneInfo.Utc);

        (items["Labels zone edge"].SummaryLine, items["Labels zone edge"].DurationMinutes, items["Labels zone edge"].Source).ShouldBe(("First line here", 30, (MeetingSource?)MeetingSource.Other));
    }

    [Test]
    public async Task List_WhenSummaryLineIsLong_ShouldCutItAt140WithAnEllipsis()
    {
        var items = await ListAsync(TimeZoneInfo.Utc);

        items["Labels last week"].SummaryLine.ShouldBe(new string('x', 139) + "…");
    }

    [Test]
    public async Task List_WhenNoSummaryLengthOrSource_ShouldLeaveThemNull()
    {
        var items = await ListAsync(TimeZoneInfo.Utc);

        var old = items["Labels old"];
        (old.SummaryLine, old.DurationMinutes, old.Source).ShouldBe((null, null, null));
    }
}
