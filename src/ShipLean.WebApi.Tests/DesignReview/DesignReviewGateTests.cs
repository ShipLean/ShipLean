using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.DesignReview;

// IDesignReviewGate: design review needs Design on too.
[TestFixture]
public class DesignReviewGateTests : ApiFixture
{
    private IDesignReviewGate Gate => Host.Services.GetRequiredService<IDesignReviewGate>();

    private async Task<Guid> ArrangeAsync(bool design, bool review)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        await connection.ExecuteAsync("UPDATE project SET design_enabled = @design, design_review_enabled = @review WHERE id = @id", new { id = project.Id, design, review });
        return project.Id;
    }

    [Test]
    public async Task Gate_WhenDesignOnAndReviewOff_ShouldRefuse()
    {
        var project = await ArrangeAsync(design: true, review: false);

        var refused = await Should.ThrowAsync<ApiException>(() => Gate.RequireEnabledAsync(project));

        refused.Code.ShouldBe(ApiErrorCodes.DesignReviewDisabled);
        (await Gate.IsEnabledAsync(project)).ShouldBeFalse();
    }

    [Test]
    public async Task Gate_WhenDesignOffAndReviewOn_ShouldRefuse()
    {
        var project = await ArrangeAsync(design: false, review: true);

        var refused = await Should.ThrowAsync<ApiException>(() => Gate.RequireEnabledAsync(project));

        refused.Code.ShouldBe(ApiErrorCodes.DesignReviewDisabled);
        (await Gate.IsEnabledAsync(project)).ShouldBeFalse();
    }

    [Test]
    public async Task Gate_WhenBothOn_ShouldPass()
    {
        var project = await ArrangeAsync(design: true, review: true);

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
