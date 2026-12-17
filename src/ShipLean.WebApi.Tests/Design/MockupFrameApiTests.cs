using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.Design;

// POST /api/projects/{id}/design/mockups/{itemKey}/frame: a member gets a relative base URL under /api/mockups/; everything else is refused as the item read is.
[TestFixture]
public class MockupFrameApiTests : MockupFrameHost
{
    private async Task<ArrangedProject> ArrangeAsync(bool designOn)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        await ProjectDesign.SetEnabledAsync(connection, project.Id, designOn);
        return project;
    }

    [Test]
    public async Task Frame_WhenMember_ShouldReturnABaseUrlUnderApiMockups()
    {
        var first = await MintAsync();
        var second = await MintAsync();

        first.ShouldStartWith("/api/mockups/");
        first.ShouldEndWith("/");
        second.ShouldNotBe(first);
    }

    [Test]
    public async Task Frame_WhenDesignOff_ShouldBeDesignDisabled()
    {
        var project = await ArrangeAsync(designOn: false);

        using var response = await Api.PostJsonAsync(FrameUrl(project.Id, "ZZZ-1"));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.DesignDisabled);
    }

    [Test]
    public async Task Frame_WhenNotAMember_ShouldBeNotFound()
    {
        using var response = await Api.ActingAs(TestUser.Kai).PostJsonAsync(FrameUrl(SeedIds.Projects.Ship));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Frame_WhenKeyIsNotAFeature_ShouldBeNotFound()
    {
        var project = await ArrangeAsync(designOn: true);

        using var response = await Api.PostJsonAsync(FrameUrl(project.Id, "SHIP-90"));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Frame_ShouldRecordMockupOpened()
    {
        var recorder = (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

        await MintAsync();

        recorder.Events.Count(e => e.Name == UsageEventNames.DesignMockupOpened && e.ProjectId == SeedIds.Projects.Ship).ShouldBe(1);
    }
}
