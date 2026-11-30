using System.Text.Json;
using System.Text.Json.Nodes;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Meetings;
using ShipLean.TestSupport;
using Shouldly;

namespace ShipLean.UnitTest.Dtos.Meetings;

[TestFixture]
public class MeetingShapesTests
{
    [TestCase("meeting-with-transcript.json")]
    [TestCase("meeting-without-transcript.json")]
    public void MeetingDto_WhenRoundTripped_ShouldMatchTheFixture(string file)
    {
        MeetingDtoFixture.SurvivesRoundTrip<MeetingDto>(MeetingDtoFixture.Read(file)).ShouldBeTrue();
    }

    [Test]
    public void MeetingDto_WhenTranscriptNotAsked_ShouldHaveNullTextAndAFlag()
    {
        var withTranscript = MeetingDtoFixture.Deserialize<MeetingDto>("meeting-with-transcript.json");
        var without = MeetingDtoFixture.Deserialize<MeetingDto>("meeting-without-transcript.json");

        (withTranscript.HasTranscript, withTranscript.Transcript is not null).ShouldBe((true, true));
        (without.HasTranscript, without.Transcript, without.DurationMinutes, without.TranscriptEditedAt).ShouldBe((false, null, null, null));
        withTranscript.Attendees.Select(a => (a.MemberId is null, a.MemberName is null)).ShouldBe([(false, false), (false, false), (true, true)]);
        withTranscript.StartedAt.Offset.ShouldBe(TimeSpan.Zero);
    }

    [Test]
    public void MeetingListDto_WhenRoundTripped_ShouldMatchTheFixtureNewestFirst()
    {
        var node = MeetingDtoFixture.Read("meeting-list.json");

        var list = MeetingDtoFixture.Deserialize<MeetingListDto>("meeting-list.json");

        MeetingDtoFixture.SurvivesRoundTrip<MeetingListDto>(node).ShouldBeTrue();
        list.Items.Select(i => i.StartedAt).ShouldBeInOrder(SortDirection.Descending);
        list.Total.ShouldBe(list.Items.Count);
        list.TextAttendees.ShouldBe(["Matt (Contoso)", "Speaker 3"]);
    }

    [Test]
    public void AddMeetingResultDto_WhenRoundTripped_ShouldReportOneMatchedAndTwoUnmatched()
    {
        var node = MeetingDtoFixture.Read("add-meeting-result.json");

        var result = MeetingDtoFixture.Deserialize<AddMeetingResultDto>("add-meeting-result.json");

        MeetingDtoFixture.SurvivesRoundTrip<AddMeetingResultDto>(node).ShouldBeTrue();
        result.AttendeeMatches.Select(m => m.Matched).ShouldBe([true, false, false]);
        result.AttendeeMatches.Select(m => m.MemberId).ShouldBe([SeedIds.Users.Joel, null, null]);
        result.Meeting.Attendees.Select(a => a.MemberId).ShouldBe(result.AttendeeMatches.Select(m => m.MemberId));
    }

    [Test]
    public void LinkedMeetingDto_WhenRoundTripped_ShouldMatchTheFixtureWithoutATranscriptField()
    {
        var node = MeetingDtoFixture.Read("linked-meeting.json");

        var linked = MeetingDtoFixture.Deserialize<LinkedMeetingDto[]>("linked-meeting.json");

        MeetingDtoFixture.SurvivesRoundTrip<LinkedMeetingDto[]>(node).ShouldBeTrue();
        linked.Select(l => l.Summary is null).ShouldBe([false, true]);
        node[0]!.AsObject().ContainsKey("transcript").ShouldBeFalse();
    }

    [TestCase("add", typeof(AddMeetingRequest))]
    [TestCase("addMinimal", typeof(AddMeetingRequest))]
    [TestCase("update", typeof(UpdateMeetingRequest))]
    public void Request_WhenRoundTripped_ShouldMatchTheFixture(string name, Type shape)
    {
        var node = MeetingDtoFixture.Read("requests.json", name);

        var value = node.Deserialize(shape, MeetingDtoFixture.Options);

        JsonNode.DeepEquals(node, JsonSerializer.SerializeToNode(value, shape, MeetingDtoFixture.Options)).ShouldBeTrue();
    }

    [Test]
    public void UpdateMeetingRequest_WhenAnAttendeeChangeHasNoMember_ShouldMeanBackToText()
    {
        var update = MeetingDtoFixture.Deserialize<UpdateMeetingRequest>("requests.json", "update");

        update.Attendees!.Select(c => (c.Position, c.MemberId)).ShouldBe([(2, SeedIds.Users.Priya), (1, (Guid?)null)]);
    }

    [Test]
    public void MeetingsDisabled_WhenSerialisedAsAnApiError_ShouldMatchTheFixtureAndRefuse403()
    {
        var node = MeetingDtoFixture.Read("meetings-disabled-error.json");

        var error = MeetingDtoFixture.Deserialize<ApiError>("meetings-disabled-error.json");

        MeetingDtoFixture.SurvivesRoundTrip<ApiError>(node).ShouldBeTrue();
        error.Code.ShouldBe(ApiErrorCodes.MeetingsDisabled);
        ApiErrorCodes.All.ShouldContain(error.Code);
        ApiException.MeetingsDisabled(error.Error).Status.ShouldBe(403);
    }
}
