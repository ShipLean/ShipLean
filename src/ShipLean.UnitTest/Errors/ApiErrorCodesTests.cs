using ShipLean.Contracts.Errors;
using Shouldly;

namespace ShipLean.UnitTest.Errors;

[TestFixture]
public class ApiErrorCodesTests
{
    [Test]
    public void StatusFor_ShouldMapEveryCode()
    {
        foreach (var code in ApiErrorCodes.All)
        {
            ApiErrorCodes.StatusFor(code).ShouldBeInRange(400, 599);
        }
    }

    [TestCase(ApiErrorCodes.SlugTaken, 409)]
    [TestCase(ApiErrorCodes.LinkDuplicate, 409)]
    [TestCase(ApiErrorCodes.LinkInvalidUrl, 400)]
    [TestCase(ApiErrorCodes.NotMarkdown, 400)]
    [TestCase(ApiErrorCodes.NotVideo, 400)]
    [TestCase(ApiErrorCodes.NotHtml, 400)]
    [TestCase(ApiErrorCodes.MarkdownTooLarge, 400)]
    [TestCase(ApiErrorCodes.RepositoryTaken, 409)]
    [TestCase(ApiErrorCodes.NoRepoUrl, 400)]
    [TestCase(ApiErrorCodes.NotMember, 400)]
    [TestCase(ApiErrorCodes.IntakeOn, 409)]
    [TestCase(ApiErrorCodes.NotTaskOrBug, 400)]
    [TestCase(ApiErrorCodes.BadSha, 400)]
    [TestCase(ApiErrorCodes.RepoUnreadable, 422)]
    [TestCase(ApiErrorCodes.ExternalIdTaken, 409)]
    [TestCase(ApiErrorCodes.DesignDisabled, 403)]
    [TestCase(ApiErrorCodes.DesignReviewDisabled, 403)]
    [TestCase(ApiErrorCodes.NotADesign, 400)]
    [TestCase(ApiErrorCodes.DesignAgentBusy, 409)]
    [TestCase(ApiErrorCodes.RitualsDisabled, 403)]
    [TestCase(ApiErrorCodes.FindingsDisabled, 403)]
    [TestCase(ApiErrorCodes.SprintsDisabled, 403)]
    [TestCase(ApiErrorCodes.StateLocked, 409, TestName = "ApiErrorCodes_WhenStateLocked_ShouldBeConflict")]
    public void StatusFor_WhenANarrowedCode_ShouldMatchItsParent(string code, int status)
    {
        ApiErrorCodes.StatusFor(code).ShouldBe(status);
        ApiErrorCodes.All.ShouldContain(code);
    }
}
