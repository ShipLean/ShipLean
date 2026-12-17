using ShipLean.TestSupport;

namespace ShipLean.AcceptanceTests.Lanes.Design;

[TestFixture]
public class DesignSeedTests : DesignSeededTest
{
    [Test]
    public async Task Seed_ShouldServeShip104sPageBytes()
    {
        var response = await Page.APIRequest.GetAsync($"/api/attachments/{SeedIds.Design.Page}/content");

        response.Ok.ShouldBeTrue();
        (await response.TextAsync()).ShouldContain("Dashboard widgets");
    }
}
