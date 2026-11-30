using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Meetings.Http;

// Contract tests for behaviour the fakes do not have yet. Each is red on purpose until the task in its name replaces the fake.
[TestFixture]
public class MeetingsWaveOneContractTests : ApiFixture
{
    [Test]
    public async Task Post_WhenAttendeeNamesAMember_ShouldMatchItSHIP2348()
    {
        using var response = await Api.PostJsonAsync($"api/projects/{SeedIds.Projects.Ship}/meetings", new { title = "Match", startedAt = "2026-10-19T09:10:00+00:00", attendees = new[] { "Joel Dickson" } });

        var result = (await response.Content.ReadFromJsonAsync<JsonElement>());
        result.GetProperty("attendeeMatches")[0].GetProperty("matched").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task Patch_WhenTranscriptSent_ShouldOverwriteItSHIP2349()
    {
        using var patch = await Api.PatchJsonAsync("api/meetings/SHIP-88", new { revision = 1, transcript = "Redacted" });
        patch.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var get = await Api.GetAsync("api/meetings/SHIP-88?includeTranscript=true");

        (await get.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("transcript").GetString().ShouldBe("Redacted");
    }
}
