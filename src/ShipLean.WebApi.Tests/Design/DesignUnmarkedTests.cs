using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Design;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Design;

// IDesignMockupReads.UnmarkedAsync on the seeded SHIP-104, after unmarking one picture.
[TestFixture]
public class DesignUnmarkedTests : ApiFixture
{
    [Test]
    public async Task Unmarked_WhenOnePictureUnmarked_ShouldListOnlyThatPictureOnShip104()
    {
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync("UPDATE attachment SET screen_mockup = false WHERE id = @id", new { id = SeedIds.Design.ScreenDark });
        }

        using var scope = Host.Services.CreateScope();
        var reads = scope.ServiceProvider.GetRequiredService<IDesignMockupReads>();
        var all = await reads.UnmarkedAsync(SeedIds.Projects.Ship);
        var one = await reads.UnmarkedAsync(SeedIds.Projects.Ship, "SHIP-104");

        // The seeded design review.html (SHIP-104) is a design to review, so it shows in Mock-ups and not here.
        all.Where(f => f.Key == "SHIP-104").Select(f => f.Names).ShouldBe([["dashboard-dark.png"]]);
        one.ShouldHaveSingleItem().Names.ShouldBe(["dashboard-dark.png"]);
    }

    [Test]
    public async Task Unmarked_WhenAPageIsADesign_ShouldLeaveItOut()
    {
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync("UPDATE attachment SET design = false WHERE id = @id", new { id = SeedIds.DesignReview.Page });
        }

        using var scope = Host.Services.CreateScope();
        var reads = scope.ServiceProvider.GetRequiredService<IDesignMockupReads>();
        var one = await reads.UnmarkedAsync(SeedIds.Projects.Ship, "SHIP-104");
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync("UPDATE attachment SET design = true WHERE id = @id", new { id = SeedIds.DesignReview.Page });
        }

        var asDesign = await reads.UnmarkedAsync(SeedIds.Projects.Ship, "SHIP-104");

        one.SelectMany(f => f.Names).ShouldContain("review.html");
        asDesign.SelectMany(f => f.Names).ShouldNotContain("review.html");
    }
}
