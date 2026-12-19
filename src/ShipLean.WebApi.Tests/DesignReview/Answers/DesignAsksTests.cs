using System.Text;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.DesignReview;
using ShipLean.TestSupport;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.DesignReview.Answers;

// The Asks and Answers of GET .../design/reviews/{itemKey} on SHIP-104's seeded design, whose forms name D4, D5 and Q2.
[TestFixture]
[NonParallelizable]
public class DesignAsksTests : DesignAnswerFixture
{
    private static string PageUrl => $"api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104?name={Design}";

    [Test]
    [Order(1)]
    public async Task Asks_WhenTheDesignNamesD4AndQ2_ShouldListThemWithTheirOptions()
    {
        var page = await Api.GetAsync<DesignReviewDto>(PageUrl);

        page.Asks.Select(a => a.Ref).ShouldBe([SeedIds.DesignReview.DecisionD4, SeedIds.DesignReview.DecisionD5, SeedIds.DesignReview.QuestionQ2]);
        var d4 = page.Asks.Single(a => a.Ref == "D4");
        (d4.Kind, d4.Number, d4.SettledLabel).ShouldBe((DesignAskKind.Decision, 4, null));
        d4.Options.Select(o => o.Value).ShouldBe(["recommended", "alternative:1"]);
        var q2 = page.Asks.Single(a => a.Ref == "Q2");
        (q2.Kind, q2.Number).ShouldBe((DesignAskKind.Question, 2));
        q2.Options.ShouldBeEmpty();
    }

    [Test]
    [Order(2)]
    public async Task Asks_WhenTheDesignNamesAMissingNumber_ShouldLeaveItOut()
    {
        var html = "<form data-lavish-question=\"D4\"></form><form data-lavish-question=\"D77\"></form><form data-lavish-question=\"Q88\"></form><form data-lavish-question=\"colour\"></form>";
        using var scope = Host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IAttachmentStore>().AddAsync(
            SeedIds.DesignReview.Feature, "extra.html", "text/html", new MemoryStream(Encoding.UTF8.GetBytes(html)), design: true);

        var page = await Api.GetAsync<DesignReviewDto>($"api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104?name=extra.html");

        page.Asks.Select(a => a.Ref).ShouldBe(["D4"]);
    }

    [Test]
    [Order(3)]
    public async Task Asks_WhenTheFeatureWithdrewTheDecision_ShouldLeaveItOut()
    {
        await using (var connection = await OpenDatabaseAsync())
        {
            await Dapper.SqlMapper.ExecuteAsync(connection, "UPDATE decision SET state = 'withdrawn' WHERE work_item_id = @id AND number = 5", new { id = SeedIds.DesignReview.Feature });
        }

        var page = await Api.GetAsync<DesignReviewDto>(PageUrl);

        page.Asks.Select(a => a.Ref).ShouldBe(["D4", "Q2"]);
    }
}
