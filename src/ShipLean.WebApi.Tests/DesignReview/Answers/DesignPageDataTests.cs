using System.Net.Http.Json;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Design;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.DesignReview.Answers;

// The data the Feature's mock-up strip, Design › Mock-ups and the attach dialog show about a design (P1, P2, P3 of SHIP-2551's review).
[TestFixture]
public class DesignPageDataTests : DesignAnswerFixture
{
    private static string MockupsUrl => $"api/projects/{SeedIds.Projects.Ship}/design/mockups";

    [Test]
    public async Task FeatureMockups_WhenADesignHasThreeVersionsAndAnOpenAsk_ShouldCarryItsVersionAndToAnswer()
    {
        var number = await RecordDecisionAsync();
        await AddDesignAsync("pagedata.html");
        await AddDesignAsync("pagedata.html");
        await AddDesignAsync("pagedata.html", $"D{number}");

        var feature = await Api.GetAsync<FeatureMockupsDto>($"{MockupsUrl}/SHIP-104");

        var page = feature.Pages.Single(p => p.Name == "pagedata.html");
        (page.Design, page.Version!.Version, page.Version.Versions, page.ToAnswer).ShouldBe((true, 3, 3, 1));
        page.Version.UploadedLabel.ShouldNotBeNullOrEmpty();
    }

    [Test]
    public async Task DesignMockups_WhenReviewIsOn_ShouldListEachDesign()
    {
        await AddDesignAsync("pagelist.html");

        var list = await Api.GetAsync<DesignMockupsDto>(MockupsUrl);

        list.Features.Single(f => f.Key == "SHIP-104").Designs!.Select(d => d.Name).ShouldContain("pagelist.html");
    }

    [Test]
    public async Task Check_WhenReplacingADesign_ShouldBeADesignBecomingTheNextVersion()
    {
        await AddDesignAsync("pagecheck.html");
        await AddDesignAsync("pagecheck.html");

        using var response = await Api.PostJsonAsync(
            $"api/work-items/{SeedIds.DesignReview.Feature}/attachments/check", new AttachmentCheckRequest([new("pagecheck.html", 5, "text/html"), new("plain.png", 5, "image/png")]));

        var files = (await response.Content.ReadFromJsonAsync<AttachmentCheckDto>())!.Files;
        (files[0].Design, files[0].NextVersion, files[1].Design, files[1].NextVersion).ShouldBe((true, 3, false, null));
    }
}
