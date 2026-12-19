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

        var reads = Host.Services.GetRequiredService<IDesignMockupReads>();
        var all = await reads.UnmarkedAsync(SeedIds.Projects.Ship);
        var one = await reads.UnmarkedAsync(SeedIds.Projects.Ship, "SHIP-104");

        // The seeded design review.html (SHIP-104) is unmarked as a screen mock-up too, so it is listed beside the picture.
        all.Where(f => f.Key == "SHIP-104").Select(f => f.Names).ShouldBe([["dashboard-dark.png", "review.html"]]);
        one.ShouldHaveSingleItem().Names.ShouldBe(["dashboard-dark.png", "review.html"]);
    }
}
