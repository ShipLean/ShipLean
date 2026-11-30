using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Meetings;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Meetings.Http;

// The Meetings setting: off, all four routes refuse with meetings_disabled; on, they work. The scenario turns SHIP's flag off and on.
[TestFixture]
public class MeetingsGateTests : ApiFixture
{
    private const string Message = "Meetings are turned off for this project. A project admin can turn them on in Settings.";

    private static readonly string ListUrl = $"api/projects/{SeedIds.Projects.Ship}/meetings";

    private string _key = null!;

    [OneTimeSetUp]
    public async Task ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        _key = (await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Gate meeting").InsertAsync(connection)).Key;
    }

    private async Task SetAsync(bool enabled)
    {
        await using var connection = await OpenDatabaseAsync();
        await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Ship, enabled);
    }

    private static async Task<(string Code, string Error)> RefusalAsync(HttpResponseMessage response)
    {
        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden);
        return (error.Code, error.Error);
    }

    [Test]
    public async Task List_WhenOff_ShouldRefuseWithMeetingsDisabled()
    {
        await SetAsync(false);

        using var response = await Api.GetAsync(ListUrl);

        (await RefusalAsync(response)).ShouldBe((ApiErrorCodes.MeetingsDisabled, Message));
    }

    [Test]
    public async Task Post_WhenOff_ShouldRefuseWithMeetingsDisabled()
    {
        await SetAsync(false);

        using var response = await Api.PostJsonAsync(ListUrl, new { title = "x", startedAt = "2026-10-19T09:10:00+00:00" });

        (await RefusalAsync(response)).ShouldBe((ApiErrorCodes.MeetingsDisabled, Message));
    }

    [Test]
    public async Task Get_WhenOff_ShouldRefuseWithMeetingsDisabled()
    {
        await SetAsync(false);

        using var response = await Api.GetAsync($"api/meetings/{_key}");

        (await RefusalAsync(response)).ShouldBe((ApiErrorCodes.MeetingsDisabled, Message));
    }

    [Test]
    public async Task Patch_WhenOff_ShouldRefuseWithMeetingsDisabled()
    {
        await SetAsync(false);

        using var response = await Api.PatchJsonAsync($"api/meetings/{_key}", new { revision = 1 });

        (await RefusalAsync(response)).ShouldBe((ApiErrorCodes.MeetingsDisabled, Message));
    }

    [Test]
    public async Task Routes_WhenOn_ShouldWork()
    {
        await SetAsync(true);

        using var list = await Api.GetAsync(ListUrl);
        using var get = await Api.GetAsync($"api/meetings/{_key}");
        using var post = await Api.PostJsonAsync(ListUrl, new { title = "On", startedAt = "2026-10-19T09:10:00+00:00" });
        using var patch = await Api.PatchJsonAsync($"api/meetings/{_key}", new { revision = 1 });

        new[] { list.StatusCode, get.StatusCode, post.StatusCode, patch.StatusCode }.ShouldAllBe(c => c == HttpStatusCode.OK);
    }

    [Test]
    public async Task Get_WhenOffAndNotMember_ShouldReturnNotFoundNotTheGate()
    {
        await SetAsync(false);

        using var response = await Api.ActingAs(TestUser.Kai).GetAsync($"api/meetings/{_key}");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task IsEnabledAsync_WhenColumnChanges_ShouldReflectIt()
    {
        var gate = Host.Services.GetRequiredService<IMeetingsGate>();
        await SetAsync(false);
        var off = await gate.IsEnabledAsync(SeedIds.Projects.Ship);
        await SetAsync(true);
        var on = await gate.IsEnabledAsync(SeedIds.Projects.Ship);

        (off, on).ShouldBe((false, true));
    }
}
