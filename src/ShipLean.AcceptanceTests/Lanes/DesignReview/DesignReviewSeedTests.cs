using ShipLean.TestSupport;

namespace ShipLean.AcceptanceTests.Lanes.DesignReview;

[TestFixture]
public class DesignReviewSeedTests : DesignReviewSeededTest
{
    [Test]
    public async Task Seed_ShouldServeShip104sDesignBytes()
    {
        var response = await Page.APIRequest.GetAsync($"/api/attachments/{SeedIds.DesignReview.Design}/content");

        response.Ok.ShouldBeTrue();
        (await response.TextAsync()).ShouldContain("data-lavish-question=\"D4\"");
    }
}
