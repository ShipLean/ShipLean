using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Meetings;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Meetings.Reads;

// The real reads, on PAY (no seeded meetings): get with and without the transcript, newest first, each filter, removed meetings.
[TestFixture]
public class MeetingReadsTests : ApiFixture
{
    private static readonly DateTimeOffset Day = new(2026, 10, 19, 9, 10, 0, TimeSpan.Zero);

    private IMeetingStore _store = null!;
    private string _early = null!;
    private string _middle = null!;
    private string _late = null!;
    private string _removed = null!;

    [OneTimeSetUp]
    public async Task ArrangeAsync()
    {
        _store = Host.Services.GetRequiredService<IMeetingStore>();
        await using var connection = await OpenDatabaseAsync();
        var feature = await new WorkItemBuilder(SeedIds.Projects.Pay).WithType("feature").InsertAsync(connection);
        _early = (await new MeetingBuilder(SeedIds.Projects.Pay).WithTitle("Kickoff").StartedAt(Day).WithSummary("Agreed the **vault** contract").WithTranscript("Zebra crossing secret")
            .WithDuration(45).WithSource(MeetingSource.Plaud).WithAttendee("Joel", SeedIds.Users.Joel).WithAttendee("Speaker 3").InsertAsync(connection)).Key;
        _middle = (await new MeetingBuilder(SeedIds.Projects.Pay).WithTitle("Vendor call").StartedAt(Day.AddDays(1).AddHours(5)).LinkedTo(feature).WithAttendee("Priya Shah").InsertAsync(connection)).Key;
        _late = (await new MeetingBuilder(SeedIds.Projects.Pay).WithTitle("Retro").StartedAt(Day.AddDays(3)).LinkedTo(feature, meetingIsSource: false).WithAttendee("speaker 3").WithAttendee("alex lower").InsertAsync(connection)).Key;
        _removed = (await new MeetingBuilder(SeedIds.Projects.Pay).WithTitle("Deleted one").StartedAt(Day.AddDays(2)).WithAttendee("Ghost Writer").Removed().InsertAsync(connection)).Key;
    }

    private async Task<string[]> KeysAsync(MeetingFilter filter) => [.. (await _store.ListAsync(SeedIds.Projects.Pay, filter, CancellationToken.None)).Items.Select(i => i.Key)];

    private static MeetingFilter Filter(DateTimeOffset? from = null, DateTimeOffset? to = null, string? attendee = null, bool unlinked = false, string? words = null)
        => new(from, to, attendee, unlinked, words);

    [Test]
    public async Task Get_WhenTranscriptNotAsked_ShouldLeaveItOutButSayItExists()
    {
        var meeting = await _store.GetAsync(_early, false);

        (meeting.Transcript, meeting.HasTranscript).ShouldBe((null, true));
    }

    [Test]
    public async Task Get_WhenTranscriptAsked_ShouldReturnIt()
    {
        var meeting = await _store.GetAsync(_early, true);

        meeting.Transcript.ShouldBe("Zebra crossing secret");
    }

    [Test]
    public async Task Get_WhenMeeting_ShouldMapEveryField()
    {
        var meeting = await _store.GetAsync(_early, false);

        meeting.ShouldSatisfyAllConditions(
            () => meeting.Title.ShouldBe("Kickoff"),
            () => meeting.StartedAt.ShouldBe(Day),
            () => meeting.StartedAtLabel.ShouldBe("Mon 19 Oct, 09:10"),
            () => meeting.DurationMinutes.ShouldBe(45),
            () => meeting.Source.ShouldBe(MeetingSource.Plaud),
            () => meeting.Summary.ShouldBe("Agreed the **vault** contract"),
            () => meeting.Attendees.Select(a => (a.Position, a.Name, a.MemberId == null)).ShouldBe([(1, "Joel", false), (2, "Speaker 3", true)]),
            () => meeting.Attendees[0].MemberName.ShouldNotBeNullOrEmpty(),
            () => meeting.LinkCount.ShouldBe(0),
            () => meeting.OpenUrl.ShouldBe($"/p/PAY/meetings/{_early}"),
            () => meeting.Revision.ShouldBe(1));
    }

    [Test]
    public async Task Get_WhenMeetingHasLinks_ShouldCountBothEnds()
    {
        var asSource = await _store.GetAsync(_middle, false);
        var asTarget = await _store.GetAsync(_late, false);

        (asSource.LinkCount, asTarget.LinkCount).ShouldBe((1, 1));
    }

    [Test]
    public async Task Get_WhenKeyIsRemovedOrUnknown_ShouldThrowNotFound()
    {
        var removed = await Should.ThrowAsync<ApiException>(async () => await _store.GetAsync(_removed, false));
        var unknown = await Should.ThrowAsync<ApiException>(async () => await _store.GetAsync("PAY-999999", false));

        (removed.Code, unknown.Code).ShouldBe((ApiErrorCodes.NotFound, ApiErrorCodes.NotFound));
    }

    [Test]
    public async Task List_WhenNoFilter_ShouldBeNewestFirstWithoutRemoved()
    {
        var list = await _store.ListAsync(SeedIds.Projects.Pay, Filter(), CancellationToken.None);

        string.Join(",", list.Items.Select(i => i.Key)).ShouldBe($"{_late},{_middle},{_early}");
        list.Total.ShouldBe(3);
    }

    [Test]
    public async Task List_WhenFromAndTo_ShouldKeepTheRange()
    {
        var keys = await KeysAsync(Filter(from: Day.AddHours(1), to: Day.AddDays(2)));

        keys.ShouldBe([_middle]);
    }

    [Test]
    public async Task List_WhenAttendeeIsAMemberId_ShouldMatchThatMember()
    {
        var keys = await KeysAsync(Filter(attendee: SeedIds.Users.Joel.ToString()));

        keys.ShouldBe([_early]);
    }

    [Test]
    public async Task List_WhenAttendeeIsText_ShouldMatchIgnoringCase()
    {
        var keys = await KeysAsync(Filter(attendee: "priya SHAH"));

        keys.ShouldBe([_middle]);
    }

    [Test]
    public async Task List_WhenUnlinked_ShouldKeepOnlyMeetingsWithNoLinkOnEitherEnd()
    {
        var keys = await KeysAsync(Filter(unlinked: true));

        keys.ShouldBe([_early]);
    }

    [Test]
    public async Task List_WhenWordsInTitleOrSummary_ShouldMatchEveryWord()
    {
        var byTitle = await KeysAsync(Filter(words: "vendor"));
        var bySummary = await KeysAsync(Filter(words: "VAULT contract"));
        var mixed = await KeysAsync(Filter(words: "kickoff vault"));

        byTitle.ShouldBe([_middle]);
        bySummary.ShouldBe([_early]);
        mixed.ShouldBe([_early]);
    }

    [Test]
    public async Task List_WhenWordsOnlyInTranscript_ShouldNotMatch()
    {
        var keys = await KeysAsync(Filter(words: "zebra"));

        keys.ShouldBeEmpty();
    }

    [Test]
    public async Task List_WhenListed_ShouldCarryAttendeesAndCounts()
    {
        var list = await _store.ListAsync(SeedIds.Projects.Pay, Filter(words: "kickoff"), CancellationToken.None);

        list.Items.Single().Attendees.Select(a => a.Name).ShouldBe(["Joel", "Speaker 3"]);
    }

    [Test]
    public async Task List_WhenOtherProject_ShouldNotShowThesePayMeetings()
    {
        var list = await _store.ListAsync(SeedIds.Projects.Mob, Filter(), CancellationToken.None);

        list.Items.ShouldBeEmpty();
    }

    [Test]
    public async Task List_WhenListed_ShouldCarryTheDistinctTextAttendeesSortedIgnoringCaseWithoutMembersOrRemovedMeetings()
    {
        var list = await _store.ListAsync(SeedIds.Projects.Pay, Filter(), CancellationToken.None);

        // "Speaker 3" and "speaker 3" are one name; Joel is a member; Ghost Writer is only on the removed meeting.
        list.TextAttendees.Select(n => n.ToLowerInvariant()).ShouldBe(["alex lower", "priya shah", "speaker 3"]);
    }

    [Test]
    public async Task List_WhenFiltered_ShouldStillCarryEveryTextAttendeeOfTheProject()
    {
        var list = await _store.ListAsync(SeedIds.Projects.Pay, Filter(words: "kickoff"), CancellationToken.None);

        list.Items.Count.ShouldBe(1);
        list.TextAttendees.Count.ShouldBe(3);
    }

    [Test]
    public async Task List_WhenOtherProject_ShouldNotCarryThesePayTextAttendees()
    {
        var list = await _store.ListAsync(SeedIds.Projects.Mob, Filter(), CancellationToken.None);

        list.TextAttendees.ShouldNotContain("Speaker 3");
    }
}
