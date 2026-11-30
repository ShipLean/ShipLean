using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Links;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using Shouldly;

namespace ShipLean.WebApi.Tests.Links;

// A related link between a meeting and a work item (or another meeting) lists on both ends of the link, whichever end made it.
[TestFixture]
public class MeetingLinksBothWaysTests : ApiFixture
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };
    private static readonly DateTimeOffset Started = new(2026, 10, 19, 9, 10, 0, TimeSpan.Zero);

    private async Task<(Guid Id, string Key)> FeatureAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        var id = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").WithTitle("Meeting target").InsertAsync(connection);
        return (id, await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id }));
    }

    private async Task<(Guid Id, string Key)> MeetingAsync(string title, Guid? projectId = null, string? summary = null)
    {
        await using var connection = await OpenDatabaseAsync();
        var builder = new MeetingBuilder(projectId ?? SeedIds.Projects.Ship).WithTitle(title).StartedAt(Started);
        return await (summary is null ? builder : builder.WithSummary(summary)).InsertAsync(connection);
    }

    private Task<HttpResponseMessage> LinkAsync(Guid from, string toKey) => Api.PostJsonAsync($"api/work-items/{from}/work-item-links", new { targetKey = toKey, type = "related" });

    private async Task<IReadOnlyList<LinkDto>> LinksOfAsync(string key)
    {
        using var response = await Api.GetAsync($"api/projects/{SeedIds.Projects.Ship}/work-items/by-key/{key}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<WorkItemDto>(Wire))!.Links;
    }

    [Test]
    public async Task Link_WhenMeetingToFeature_ShouldShowOnBothItems()
    {
        var feature = await FeatureAsync();
        var meeting = await MeetingAsync("Kickoff", summary: "Agreed the scope.");

        using var response = await LinkAsync(meeting.Id, feature.Key);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var onFeature = (await LinksOfAsync(feature.Key)).ShouldHaveSingleItem();
        (onFeature.Type, onFeature.Key, onFeature.Title, onFeature.Meeting?.StartedAtLabel).ShouldBe((LinkType.Related, meeting.Key, "Kickoff", "Mon 19 Oct, 09:10"));
        onFeature.Meeting!.Summary.ShouldBe("Agreed the scope.");
        var onMeeting = (await LinksOfAsync(meeting.Key)).ShouldHaveSingleItem();
        (onMeeting.Key, onMeeting.Meeting).ShouldBe((feature.Key, null));
    }

    [Test]
    public async Task Link_WhenFeatureToMeeting_ShouldShowOnBothItems()
    {
        var feature = await FeatureAsync();
        var meeting = await MeetingAsync("Retro");

        using var response = await LinkAsync(feature.Id, meeting.Key);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var onFeature = (await LinksOfAsync(feature.Key)).ShouldHaveSingleItem();
        (onFeature.Key, onFeature.Title, onFeature.Meeting?.StartedAtLabel).ShouldBe((meeting.Key, "Retro", "Mon 19 Oct, 09:10"));
        var onMeeting = (await LinksOfAsync(meeting.Key)).ShouldHaveSingleItem();
        (onMeeting.Key, onMeeting.Title, onMeeting.Meeting).ShouldBe((feature.Key, "Meeting target", null));
    }

    [Test]
    public async Task Read_WhenMeetingsAreOffAndTheItemLinksToAMeeting_ShouldNotListTheMeetingLink()
    {
        var feature = await FeatureAsync();
        var meeting = await MeetingAsync("Hidden while off");
        (await LinkAsync(feature.Id, meeting.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await LinksOfAsync(feature.Key)).ShouldHaveSingleItem().Key.ShouldBe(meeting.Key);
        await using var connection = await OpenDatabaseAsync();
        await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Ship, enabled: false);
        try
        {
            (await LinksOfAsync(feature.Key)).ShouldBeEmpty();
        }
        finally
        {
            await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Ship);
        }
    }

    [Test]
    public async Task Link_WhenMeetingToMeeting_ShouldShowOnBothMeetings()
    {
        var first = await MeetingAsync("First");
        var second = await MeetingAsync("Second");

        using var response = await LinkAsync(first.Id, second.Key);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await LinksOfAsync(first.Key)).ShouldHaveSingleItem().Key.ShouldBe(second.Key);
        var onSecond = (await LinksOfAsync(second.Key)).ShouldHaveSingleItem();
        (onSecond.Key, onSecond.Meeting?.StartedAtLabel).ShouldBe((first.Key, "Mon 19 Oct, 09:10"));
    }

    [Test]
    public async Task Update_WhenMeetingLinkRemovedFromItemSide_ShouldRemoveTheOneLinkRow()
    {
        var feature = await FeatureAsync();
        var meeting = await MeetingAsync("Kickoff");
        (await LinkAsync(meeting.Id, feature.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var link = (await LinksOfAsync(feature.Key)).ShouldHaveSingleItem();
        var revision = await ReadRevisionAsync(feature.Key);

        using var response = await Api.PatchJsonAsync($"api/work-items/{feature.Id}", new { expectedRevision = revision, changes = new { removeLinkIds = new[] { link.Id } } });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await LinksOfAsync(feature.Key)).ShouldBeEmpty();
        (await LinksOfAsync(meeting.Key)).ShouldBeEmpty();
        await using var connection = await OpenDatabaseAsync();
        (await connection.QuerySingleAsync<int>("SELECT count(*)::int FROM work_item_link WHERE id = @id AND archived_at IS NOT NULL", new { link.Id })).ShouldBe(1);
    }

    [Test]
    public async Task Link_WhenSameMeetingLinkedTwice_ShouldReturnLinkDuplicate()
    {
        var feature = await FeatureAsync();
        var meeting = await MeetingAsync("Kickoff");
        (await LinkAsync(feature.Id, meeting.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);

        using var response = await LinkAsync(feature.Id, meeting.Key);

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict);
        error.Code.ShouldBe(ApiErrorCodes.LinkDuplicate);
        (await LinksOfAsync(feature.Key)).ShouldHaveSingleItem();
    }

    [Test]
    public async Task Link_WhenMeetingInAnotherProject_ShouldReturnNotFound()
    {
        var feature = await FeatureAsync();
        await using (var connection = await OpenDatabaseAsync())
        {
            await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Pay);
        }

        var other = await MeetingAsync("Elsewhere", SeedIds.Projects.Pay);

        using var response = await LinkAsync(feature.Id, other.Key);

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound);
        error.Code.ShouldBe(ApiErrorCodes.NotFound);
        (await LinksOfAsync(feature.Key)).ShouldBeEmpty();
    }

    [Test]
    public async Task Read_WhenLinkedMeetingIsRemoved_ShouldNotListIt()
    {
        var feature = await FeatureAsync();
        await using (var connection = await OpenDatabaseAsync())
        {
            await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Gone").StartedAt(Started).LinkedTo(feature.Id).Removed().InsertAsync(connection);
            await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Gone too").StartedAt(Started).LinkedTo(feature.Id, meetingIsSource: false).Removed().InsertAsync(connection);
        }

        (await LinksOfAsync(feature.Key)).ShouldBeEmpty();
    }

    [Test]
    public async Task Read_WhenLinkedMeetingIsInAnotherProject_ShouldNotListIt()
    {
        var feature = await FeatureAsync();
        await using (var connection = await OpenDatabaseAsync())
        {
            await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Pay);
            await new MeetingBuilder(SeedIds.Projects.Pay).WithTitle("Elsewhere").StartedAt(Started).LinkedTo(feature.Id).InsertAsync(connection);
            await new MeetingBuilder(SeedIds.Projects.Pay).WithTitle("Elsewhere too").StartedAt(Started).LinkedTo(feature.Id, meetingIsSource: false).InsertAsync(connection);
        }

        (await LinksOfAsync(feature.Key)).ShouldBeEmpty();
    }

    // D17: with Meetings off the meeting links are omitted from the item (like get_work_item omits meetings); the rows are kept, so they list again once it is on.
    [Test]
    public async Task Read_WhenMeetingsAreOff_ShouldOmitMeetingLinksAndKeepOtherLinks()
    {
        var feature = await FeatureAsync();
        var other = await FeatureAsync();
        var meeting = await MeetingAsync("Kickoff");
        (await LinkAsync(feature.Id, meeting.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await LinkAsync(feature.Id, other.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await SetMeetingsAsync(false);

        (await LinksOfAsync(feature.Key)).ShouldHaveSingleItem().Key.ShouldBe(other.Key);

        await SetMeetingsAsync(true);
        (await LinksOfAsync(feature.Key)).Count.ShouldBe(2);
    }

    [Test]
    public async Task List_WhenItemIsLinkedToAMeeting_ShouldNotNameTheMeeting()
    {
        var feature = await FeatureAsync();
        var meeting = await MeetingAsync("Kickoff");
        (await LinkAsync(feature.Id, meeting.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);

        using var response = await Api.GetAsync($"api/projects/{SeedIds.Projects.Ship}/work-items");

        var body = await response.Content.ReadAsStringAsync();
        body.ShouldContain(feature.Key);
        body.ShouldNotContain(meeting.Key);
        body.ShouldNotContain("Kickoff");
        (await LinksOfAsync(feature.Key)).ShouldHaveSingleItem().Key.ShouldBe(meeting.Key);
    }

    private async Task SetMeetingsAsync(bool enabled)
    {
        await using var connection = await OpenDatabaseAsync();
        await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Ship, enabled);
    }

    private async Task<int> ReadRevisionAsync(string key)
    {
        using var response = await Api.GetAsync($"api/projects/{SeedIds.Projects.Ship}/work-items/by-key/{key}");
        return (await response.Content.ReadFromJsonAsync<WorkItemDto>(Wire))!.Revision;
    }

    private async Task<IReadOnlyList<WorkItemLinkRowDto>> CardsOfAsync(Guid id)
    {
        using var response = await Api.GetAsync($"api/work-items/{id}/link-cards");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<LinkCardsDto>(Wire))!.WorkItems;
    }

    private async Task<int> LiveLinkRowsAsync(Guid first, Guid second)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<int>(
            "SELECT count(*)::int FROM work_item_link WHERE link_type = 'related' AND archived_at IS NULL AND ((source_id = @first AND target_id = @second) OR (source_id = @second AND target_id = @first))",
            new { first, second });
    }

    [Test]
    public async Task Link_WhenMeetingToItemThenItemToMeeting_ShouldReturnLinkDuplicateAndKeepOneRow()
    {
        var feature = await FeatureAsync();
        var meeting = await MeetingAsync("Kickoff");
        (await LinkAsync(meeting.Id, feature.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);

        using var response = await LinkAsync(feature.Id, meeting.Key);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict)).Code.ShouldBe(ApiErrorCodes.LinkDuplicate);
        (await LiveLinkRowsAsync(feature.Id, meeting.Id)).ShouldBe(1);
    }

    [Test]
    public async Task Link_WhenItemToMeetingThenMeetingToItem_ShouldReturnLinkDuplicateAndKeepOneRow()
    {
        var feature = await FeatureAsync();
        var meeting = await MeetingAsync("Retro");
        (await LinkAsync(feature.Id, meeting.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);

        using var response = await LinkAsync(meeting.Id, feature.Key);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict)).Code.ShouldBe(ApiErrorCodes.LinkDuplicate);
        (await LiveLinkRowsAsync(feature.Id, meeting.Id)).ShouldBe(1);
    }

    [Test]
    public async Task Link_WhenMeetingLinkWasArchivedAndMadeFromTheOtherEnd_ShouldCreateIt()
    {
        var feature = await FeatureAsync();
        var meeting = await MeetingAsync("Kickoff");
        (await LinkAsync(meeting.Id, feature.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var card = (await CardsOfAsync(meeting.Id)).ShouldHaveSingleItem();
        using var archived = await Api.PostJsonAsync($"api/link-cards/{card.Id}/archive", new { });
        archived.StatusCode.ShouldBe(HttpStatusCode.NoContent, await archived.Content.ReadAsStringAsync());

        using var response = await LinkAsync(feature.Id, meeting.Key);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Link_WhenTwoItemsLinkedBothWays_ShouldKeepBothRows()
    {
        var first = await FeatureAsync();
        var second = await FeatureAsync();
        (await LinkAsync(first.Id, second.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);

        using var response = await LinkAsync(second.Id, first.Key);

        // Only links to or from a meeting list on both ends, so only they are one link whichever end made them.
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Cards_WhenMeetingLinkedToItem_ShouldListOnBothEnds()
    {
        var feature = await FeatureAsync();
        var meeting = await MeetingAsync("Kickoff");
        (await LinkAsync(meeting.Id, feature.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);

        var onFeature = (await CardsOfAsync(feature.Id)).ShouldHaveSingleItem();
        var onMeeting = (await CardsOfAsync(meeting.Id)).ShouldHaveSingleItem();

        (onFeature.Key, onFeature.Title, onFeature.Type).ShouldBe((meeting.Key, "Kickoff", LinkType.Related));
        (onMeeting.Key, onMeeting.Title, onMeeting.Type).ShouldBe((feature.Key, "Meeting target", LinkType.Related));
        onFeature.Id.ShouldBe(onMeeting.Id);
        (onFeature.Meeting?.StartedAtLabel, onFeature.Meeting?.Summary).ShouldBe(("Mon 19 Oct, 09:10", null));
        onMeeting.Meeting.ShouldBeNull();
    }

    [Test]
    public async Task Cards_WhenItemLinkedToMeeting_ShouldListOnBothEnds()
    {
        var feature = await FeatureAsync();
        var meeting = await MeetingAsync("Retro");
        (await LinkAsync(feature.Id, meeting.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);

        var onFeature = (await CardsOfAsync(feature.Id)).ShouldHaveSingleItem();
        (onFeature.Key, onFeature.Meeting?.StartedAtLabel).ShouldBe((meeting.Key, "Mon 19 Oct, 09:10"));
        var onMeeting = (await CardsOfAsync(meeting.Id)).ShouldHaveSingleItem();
        (onMeeting.Key, onMeeting.Meeting).ShouldBe((feature.Key, null));
    }

    [Test]
    public async Task Cards_WhenMeetingHasASummary_ShouldCarryItOnTheMeetingRowOfEitherEnd()
    {
        var feature = await FeatureAsync();
        var meeting = await MeetingAsync("Kickoff", summary: "Agreed the scope.");
        (await LinkAsync(feature.Id, meeting.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var other = await FeatureAsync();
        (await LinkAsync(meeting.Id, other.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await CardsOfAsync(feature.Id)).ShouldHaveSingleItem().Meeting!.Summary.ShouldBe("Agreed the scope.");
        (await CardsOfAsync(other.Id)).ShouldHaveSingleItem().Meeting!.Summary.ShouldBe("Agreed the scope.");
    }

    [Test]
    public async Task Cards_WhenTwoItemsLinkedWithoutAMeeting_ShouldListOnTheSourceOnly()
    {
        var first = await FeatureAsync();
        var second = await FeatureAsync();
        (await LinkAsync(first.Id, second.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await CardsOfAsync(first.Id)).ShouldHaveSingleItem().Key.ShouldBe(second.Key);
        (await CardsOfAsync(second.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task Cards_WhenMeetingsTurnedOff_ShouldHideMeetingLinksLikeTheWorkItemRead()
    {
        var feature = await FeatureAsync();
        var meeting = await MeetingAsync("Kickoff");
        (await LinkAsync(meeting.Id, feature.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await using (var connection = await OpenDatabaseAsync())
        {
            await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Ship, false);
        }

        try
        {
            (await CardsOfAsync(feature.Id)).ShouldBeEmpty();
            (await LinksOfAsync(feature.Key)).ShouldBeEmpty();
        }
        finally
        {
            await using var connection = await OpenDatabaseAsync();
            await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Ship);
        }
    }

    // The invariant under concurrency: both ends add the same Related link at the same moment, and exactly one live row results.
    [Test]
    public async Task Link_WhenBothEndsAddTheMeetingLinkAtTheSameTime_ShouldKeepExactlyOneLiveRowEachTime()
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var feature = await FeatureAsync();
            var meeting = await MeetingAsync($"Race {attempt}");

            var responses = await Task.WhenAll(LinkAsync(feature.Id, meeting.Key), LinkAsync(meeting.Id, feature.Key));
            var statuses = responses.Select(r => r.StatusCode).Order().ToArray();
            foreach (var response in responses)
            {
                response.Dispose();
            }

            statuses.ShouldBe([HttpStatusCode.Created, HttpStatusCode.Conflict], $"attempt {attempt}");
            (await LiveLinkRowsAsync(feature.Id, meeting.Id)).ShouldBe(1, $"attempt {attempt}");
        }
    }

    // Archiving from the end that did not make the link must tell both ends' open pages, since both list it.
    [Test]
    public async Task Archive_WhenMadeFromTheMeetingAndArchivedOnTheItem_ShouldPublishLinksChangedForBothEnds()
    {
        var feature = await FeatureAsync();
        var meeting = await MeetingAsync("Kickoff");
        (await LinkAsync(meeting.Id, feature.Key)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var card = (await CardsOfAsync(feature.Id)).ShouldHaveSingleItem();
        var seen = new Dictionary<Guid, TaskCompletionSource>
        {
            [feature.Id] = new(TaskCreationOptions.RunContinuationsAsynchronously),
            [meeting.Id] = new(TaskCreationOptions.RunContinuationsAsynchronously),
        };
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var onTimeout = timeout.Token.Register(() => Array.ForEach([.. seen.Values], s => s.TrySetCanceled()));
        using var subscription = Host.Services.GetRequiredService<IProjectEvents>().Subscribe(SeedIds.Projects.Ship, e =>
        {
            if (e is LinksChanged changed && seen.TryGetValue(changed.WorkItemId, out var source))
            {
                source.TrySetResult();
            }

            return Task.CompletedTask;
        });

        using var response = await Api.PostJsonAsync($"api/link-cards/{card.Id}/archive", new { });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        await Task.WhenAll(seen.Values.Select(s => s.Task));
    }
}
