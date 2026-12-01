using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Meetings;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Meetings.Reads;

// The meetings linked to a work item, from either end of a related link, newest first, without removed meetings.
[TestFixture]
public class MeetingLinksQueryTests : ApiFixture
{
    private IMeetingLinks Links => Host.Services.GetRequiredService<IMeetingLinks>();

    [Test]
    public async Task LinkedTo_WhenMeetingIsLinkSourceAndTarget_ShouldListBothNewestFirst()
    {
        await using var connection = await OpenDatabaseAsync();
        var feature = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").InsertAsync(connection);
        var older = await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Older").StartedAt(new(2026, 10, 19, 9, 10, 0, TimeSpan.Zero)).WithSummary("Older summary").LinkedTo(feature).InsertAsync(connection);
        var newer = await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Newer").StartedAt(new(2026, 10, 21, 14, 0, 0, TimeSpan.Zero)).LinkedTo(feature, meetingIsSource: false).InsertAsync(connection);

        var linked = await Links.LinkedToAsync(feature);

        linked.Select(l => (l.Key, l.Title, l.StartedAtLabel, l.Summary)).ShouldBe([(newer.Key, "Newer", "Wed 21 Oct, 14:00", null), (older.Key, "Older", "Mon 19 Oct, 09:10", "Older summary")]);
    }

    [Test]
    public async Task LinkedTo_WhenMeetingRemoved_ShouldLeaveItOut()
    {
        await using var connection = await OpenDatabaseAsync();
        var feature = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").InsertAsync(connection);
        await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Gone").LinkedTo(feature).Removed().InsertAsync(connection);

        var linked = await Links.LinkedToAsync(feature);

        linked.ShouldBeEmpty();
    }

    [Test]
    public async Task LinkedTo_WhenSeededFeature_ShouldListTheSeededMeeting()
    {
        var linked = await Links.LinkedToAsync(SeedIds.WorkItems.Ship101);

        linked.Select(l => l.Key).ShouldContain("SHIP-88");
    }

    [Test]
    public async Task LinkedTo_WhenItemHasNoMeeting_ShouldBeEmpty()
    {
        var linked = await Links.LinkedToAsync(SeedIds.WorkItems.Ship89);

        linked.ShouldBeEmpty();
    }

    [Test]
    public async Task LinkedTo_WhenMeetingIsInAnotherProject_ShouldLeaveItOut()
    {
        await using var connection = await OpenDatabaseAsync();
        var feature = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").InsertAsync(connection);
        await new MeetingBuilder(SeedIds.Projects.Pay).WithTitle("Other project").LinkedTo(feature).InsertAsync(connection);
        await new MeetingBuilder(SeedIds.Projects.Pay).WithTitle("Other project target").LinkedTo(feature, meetingIsSource: false).InsertAsync(connection);

        var linked = await Links.LinkedToAsync(feature);

        linked.ShouldBeEmpty();
    }
}
