using System.Net;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Findings;

// GET /api/projects/{projectId}/findings: membership first, then the switch (K11). Joel is a member, Kai is not.
[TestFixture]
public class FindingsViewTests : ApiFixture
{
    private async Task<string> ArrangeAsync(bool enabled)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Member));
        await ProjectFindings.SetEnabledAsync(connection, project.Id, $"App {project.Key}", enabled);
        return $"/api/projects/{project.Id}/findings";
    }

    [Test]
    public async Task FindingsView_WhenFindingsIsOff_ShouldAnswerFindingsDisabled()
    {
        var url = await ArrangeAsync(enabled: false);

        using var response = await Api.GetAsync(url);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.FindingsDisabled);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task FindingsView_WhenNotAMember_ShouldAnswerNotFound(bool enabled)
    {
        var url = await ArrangeAsync(enabled);

        using var response = await Api.ActingAs(TestUser.Kai).GetAsync(url);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task FindingsView_WhenAMemberAndFindingsIsOn_ShouldAnswer200()
    {
        var url = await ArrangeAsync(enabled: true);

        using var response = await Api.GetAsync($"{url}?installation=");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
