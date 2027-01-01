using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Sprints;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Sprints.Setting;

// The gate over the project's sprints switch, resolved from the host as its callers get it.
[TestFixture]
public class SprintsGateTests : ApiFixture
{
    private async Task<Guid> ArrangeAsync(bool sprintsEnabled)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        await connection.ExecuteAsync("UPDATE project SET sprints_enabled = @sprintsEnabled WHERE id = @id", new { sprintsEnabled, id = project.Id });
        return project.Id;
    }

    private ISprintsGate Gate => Host.Services.GetRequiredService<ISprintsGate>();

    [Test]
    public async Task RequireEnabled_WhenSprintsOff_ShouldThrowSprintsDisabled()
    {
        var projectId = await ArrangeAsync(sprintsEnabled: false);

        var refusal = await Should.ThrowAsync<ApiException>(() => Gate.RequireEnabledAsync(projectId));

        refusal.Code.ShouldBe(ApiErrorCodes.SprintsDisabled);
    }

    [Test]
    public async Task RequireEnabled_WhenSprintsOn_ShouldPass()
    {
        var projectId = await ArrangeAsync(sprintsEnabled: true);

        await Should.NotThrowAsync(() => Gate.RequireEnabledAsync(projectId));
    }
}
