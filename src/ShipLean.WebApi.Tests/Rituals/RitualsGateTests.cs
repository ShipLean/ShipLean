using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Rituals;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Rituals;

// IRitualsGate: a project with Rituals off refuses with rituals_disabled (403); a project with it on passes.
[TestFixture]
public class RitualsGateTests : ApiFixture
{
    private IRitualsGate Gate => Host.Services.GetRequiredService<IRitualsGate>();

    private async Task<Guid> ArrangeAsync(bool enabled)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        await ProjectRituals.SetEnabledAsync(connection, project.Id, enabled);
        return project.Id;
    }

    [Test]
    public async Task Gate_WhenOff_ShouldRefuseWithRitualsDisabled()
    {
        var project = await ArrangeAsync(enabled: false);

        var refused = await Should.ThrowAsync<ApiException>(() => Gate.RequireEnabledAsync(project));

        refused.Code.ShouldBe(ApiErrorCodes.RitualsDisabled);
        ApiErrorCodes.StatusFor(refused.Code).ShouldBe(403);
        refused.Message.ShouldBe("Rituals are turned off for this project. A project admin can turn them on in Settings.");
        (await Gate.IsEnabledAsync(project)).ShouldBeFalse();
    }

    [Test]
    public async Task Gate_WhenOn_ShouldPass()
    {
        var project = await ArrangeAsync(enabled: true);

        await Gate.RequireEnabledAsync(project);

        (await Gate.IsEnabledAsync(project)).ShouldBeTrue();
    }

    [Test]
    public async Task Gate_WhenProjectUnknown_ShouldBeNotFound()
    {
        var refused = await Should.ThrowAsync<ApiException>(() => Gate.RequireEnabledAsync(Guid.NewGuid()));

        refused.Code.ShouldBe(ApiErrorCodes.NotFound);
    }
}
