using System.Text.Json;
using Dapper;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Meetings.Edit;

// An attendee changed over REST (PATCH api/meetings/{key}) leaves a history entry the work item history reads.
[TestFixture]
public class MeetingAttendeeHistoryTests : ApiFixture
{
    [Test]
    public async Task Patch_WhenAnAttendeeBecomesMember_ShouldRecordTheTextAndTheMemberInHistory()
    {
        await using var connection = await OpenDatabaseAsync();
        var (id, key) = await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("REST history").WithAttendee("T. Okafor").InsertAsync(connection);

        using var response = await Api.PatchJsonAsync($"api/meetings/{key}", new { revision = 1, attendees = new[] { new { position = 1, memberId = SeedIds.Users.Priya } } });

        response.EnsureSuccessStatusCode();
        var changes = await connection.QuerySingleAsync<string>("SELECT changes::text FROM revision WHERE work_item_id = @id AND rev = 2", new { id });
        var change = JsonDocument.Parse(changes).RootElement[0];
        (change.GetProperty("field").GetString(), change.GetProperty("fromLabel").GetString(), change.GetProperty("toLabel").GetString())
            .ShouldBe(("Attendee 1", "T. Okafor", "Priya Shah (member)"));
    }

    [Test]
    public async Task Patch_WhenTheAttendeeIsAlreadyThatMember_ShouldRecordNothing()
    {
        await using var connection = await OpenDatabaseAsync();
        var (id, key) = await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("REST same").WithAttendee("Priya", SeedIds.Users.Priya).InsertAsync(connection);

        using var response = await Api.PatchJsonAsync($"api/meetings/{key}", new { revision = 1, attendees = new[] { new { position = 1, memberId = SeedIds.Users.Priya } } });

        response.EnsureSuccessStatusCode();
        (await connection.ExecuteScalarAsync<int>("SELECT count(*)::int FROM revision WHERE work_item_id = @id AND rev > 1", new { id })).ShouldBe(0);
    }
}
