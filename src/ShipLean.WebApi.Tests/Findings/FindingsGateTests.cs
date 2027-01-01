using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Findings;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Findings;

// IFindingsGate: a project with Findings off refuses with findings_disabled (403); a project with it on passes.
[TestFixture]
public class FindingsGateTests : ApiFixture
{
    private IFindingsGate Gate => Host.Services.GetRequiredService<IFindingsGate>();

    private async Task<Guid> ArrangeAsync(bool enabled)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        await ProjectFindings.SetEnabledAsync(connection, project.Id, $"App {project.Key}", enabled);
        return project.Id;
    }

    [Test]
    public async Task FindingsGate_WhenFindingsIsOff_ShouldRefuseWithFindingsDisabled()
    {
        var project = await ArrangeAsync(enabled: false);

        var refused = await Should.ThrowAsync<ApiException>(() => Gate.RequireEnabledAsync(project));

        refused.Code.ShouldBe(ApiErrorCodes.FindingsDisabled);
        ApiErrorCodes.StatusFor(refused.Code).ShouldBe(403);
        (await Gate.IsEnabledAsync(project)).ShouldBeFalse();
    }

    [Test]
    public async Task FindingsGate_WhenFindingsIsOn_ShouldPass()
    {
        var project = await ArrangeAsync(enabled: true);

        await Gate.RequireEnabledAsync(project);

        (await Gate.IsEnabledAsync(project)).ShouldBeTrue();
    }

    [Test]
    public async Task FindingsGate_WhenTheProjectIsUnknown_ShouldBeNotFound()
    {
        var refused = await Should.ThrowAsync<ApiException>(() => Gate.RequireEnabledAsync(Guid.NewGuid()));

        refused.Code.ShouldBe(ApiErrorCodes.NotFound);
    }
}
