using ShipLean.Application.Features.DesignReview.Answers;

namespace ShipLean.UnitTest.Application.DesignReview;

[TestFixture]
public class DesignAskScanTests
{
    private static IEnumerable<TestCaseData> Cases()
    {
        yield return new TestCaseData("<form data-lavish-question=\"D4\"></form><form data-lavish-question=\"Q2\"></form>", new[] { "D4", "Q2" }).SetName("TwoForms");
        yield return new TestCaseData("<form data-lavish-question='D4'></form>", new[] { "D4" }).SetName("SingleQuotes");
        yield return new TestCaseData("<form data-lavish-question=D4 class=x></form>", new[] { "D4" }).SetName("Unquoted");
        yield return new TestCaseData("<form DATA-LAVISH-QUESTION = \" D4 \"></form>", new[] { "D4" }).SetName("CaseAndSpaces");
        yield return new TestCaseData("<form data-lavish-question=\"D5\"></form><div data-lavish-question=\"D4\"></div><p data-lavish-question=\"D5\"></p>", new[] { "D5", "D4" }).SetName("PageOrderOnceEach");
        yield return new TestCaseData("<form data-lavish-question=\"layout\"></form><form data-lavish-question=\"d4\"></form><form data-lavish-question=\"D\"></form><form data-lavish-question=\"D4x\"></form><form data-lavish-question=\"D0\"></form><form data-lavish-question=\"\"></form>", Array.Empty<string>()).SetName("NotRefs");
        yield return new TestCaseData("<!-- <form data-lavish-question=\"D4\"> --><form data-lavish-question=\"Q2\"></form>", new[] { "Q2" }).SetName("InAComment");
        yield return new TestCaseData("<script>var f = '<form data-lavish-question=\"D4\">';</script><style>x{}</style><form data-lavish-question=\"D5\"></form>", new[] { "D5" }).SetName("InAScript");
        yield return new TestCaseData("<form xdata-lavish-question=\"D4\"></form><form data-lavish-question=\"D5\"></form>", new[] { "D5" }).SetName("NeedsABoundary");
        yield return new TestCaseData("<h1>No forms</h1>", Array.Empty<string>()).SetName("NoAttribute");
    }

    [TestCaseSource(nameof(Cases))]
    public void Refs_ShouldListTheDecisionAndQuestionRefsInPageOrder(string html, string[] expected)
    {
        DesignAskScan.Refs(html).ShouldBe(expected);
    }
}
