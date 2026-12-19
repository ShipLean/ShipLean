using System.Text.RegularExpressions;
using ShipLean.AcceptanceTests.Pages.Design;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.DesignReview;

// SHIP-104 with design review on and no agent connection (AC 15): the review page has no Agent tab, no Send to agent and no other mention of agents.
[TestFixture]
public class NoAgentConnectionTests : DesignReviewSeededTest
{
    [Test]
    public async Task NoAgentConnection_ShouldShowNoAgentTabSendOrMention()
    {
        await Page.GotoAsync(DesignShell.MockupPath("SHIP", "SHIP-104") + "?file=review.html");

        await Expect(Page.GetByTestId(DesignReviewTestIds.Panel)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.TabAnswers)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.TabComments)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.TabAgent)).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(DesignReviewTestIds.TabAgentDot)).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(DesignReviewTestIds.AgentSend)).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(DesignReviewTestIds.AgentState)).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(DesignReviewTestIds.AgentNextBatch)).ToHaveCountAsync(0);

        // The panel has its content before the text checks, so an empty body cannot pass them.
        var agent = new Regex("agent", RegexOptions.IgnoreCase);
        var batch = new Regex("batch", RegexOptions.IgnoreCase);
        var review = Page.GetByTestId(DesignReviewTestIds.Page);
        await Expect(Page.GetByTestId(DesignReviewTestIds.AnswersList).GetByTestId(DesignReviewTestIds.AnswerRow)).ToHaveCountAsync(3);
        await Expect(review).Not.ToContainTextAsync(agent);
        await Expect(review).Not.ToContainTextAsync(batch);

        await Page.GetByTestId(DesignReviewTestIds.TabComments).ClickAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.BodyComments).GetByTestId(DesignReviewTestIds.PinRow)).ToHaveCountAsync(1);
        await Expect(review).Not.ToContainTextAsync(agent);
        await Expect(review).Not.ToContainTextAsync(batch);
    }
}
