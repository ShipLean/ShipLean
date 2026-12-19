using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.DesignReview;

// C1: the designFrame and designUpload transfer kinds, the design mark on an upload link, and the per-design revoke.
[TestFixture]
public class DesignTransferTokenTests : ApiFixture
{
    private static readonly TimeSpan Day = TimeSpan.FromHours(24);

    private ITransferTokens Tokens => Host.Services.GetRequiredService<ITransferTokens>();

    private static NewTransfer Transfer(TransferKind kind, string name = "review.html", bool? design = null)
        => new(kind, SeedIds.DesignReview.Feature, null, name, "text/html", SeedIds.Users.Joel, null, "ShipLean", Day, Design: design);

    [Test]
    public async Task Claim_WhenDesignUploadTwice_ShouldSucceedOnce()
    {
        var token = (await Tokens.IssueAsync(Transfer(TransferKind.DesignUpload))).Token;

        var first = await Tokens.ClaimAsync(token);
        var second = await Tokens.ClaimAsync(token);

        (first, second).ShouldBe((true, false));
        (await Tokens.FindAsync(TransferKind.DesignUpload, token)).ShouldBeNull();
    }

    [Test]
    public async Task Release_WhenDesignUploadClaimed_ShouldAllowItAgain()
    {
        var token = (await Tokens.IssueAsync(Transfer(TransferKind.DesignUpload))).Token;
        (await Tokens.ClaimAsync(token)).ShouldBeTrue();

        await Tokens.ReleaseAsync(token);

        (await Tokens.ClaimAsync(token)).ShouldBeTrue();
    }

    [Test]
    public async Task Claim_WhenDesignFrame_ShouldNeverClaim()
    {
        var token = (await Tokens.IssueAsync(Transfer(TransferKind.DesignFrame))).Token;

        var claimed = await Tokens.ClaimAsync(token);

        claimed.ShouldBeFalse();
        (await Tokens.FindAsync(TransferKind.DesignFrame, token))!.Kind.ShouldBe(TransferKind.DesignFrame);
        (await Tokens.FindAsync(TransferKind.DesignUpload, token)).ShouldBeNull();
    }

    [TestCase(true)]
    [TestCase(false)]
    [TestCase(null)]
    public async Task Find_WhenIssuedWithADesignMark_ShouldReturnIt(bool? design)
    {
        var token = (await Tokens.IssueAsync(Transfer(TransferKind.DesignUpload, design: design))).Token;

        var grant = await Tokens.FindAsync(TransferKind.DesignUpload, token);

        grant.ShouldNotBeNull();
        grant.Design.ShouldBe(design);
        grant.ScreenMockup.ShouldBeNull();
    }

    [Test]
    public async Task Revoke_WhenByName_ShouldEndOnlyThatNamesUnusedTokens()
    {
        var name = $"revoke-{Guid.NewGuid():N}.html";
        var mine = (await Tokens.IssueAsync(Transfer(TransferKind.DesignUpload, name))).Token;
        var other = (await Tokens.IssueAsync(Transfer(TransferKind.DesignUpload, "other.html"))).Token;
        var spent = (await Tokens.IssueAsync(Transfer(TransferKind.DesignUpload, name))).Token;
        (await Tokens.ClaimAsync(spent)).ShouldBeTrue();

        await Tokens.RevokeAsync(TransferKind.DesignUpload, SeedIds.DesignReview.Feature, name);

        (await Tokens.FindAsync(TransferKind.DesignUpload, mine)).ShouldBeNull();
        (await Tokens.FindAsync(TransferKind.DesignUpload, other)).ShouldNotBeNull();
        await using var database = await OpenDatabaseAsync();
        (await database.QuerySingleAsync<bool>("SELECT revoked_at IS NULL FROM transfer_token WHERE name = @name AND used_at IS NOT NULL", new { name })).ShouldBeTrue();
        (await Tokens.ClaimAsync(mine)).ShouldBeFalse();
    }

    [Test]
    public async Task Revoke_WhenByNameInATransaction_ShouldUndoOnRollback()
    {
        var token = (await Tokens.IssueAsync(Transfer(TransferKind.DesignUpload))).Token;
        await using var database = await OpenDatabaseAsync();
        await using (var transaction = await database.BeginTransactionAsync())
        {
            await Tokens.RevokeAsync(TransferKind.DesignUpload, SeedIds.DesignReview.Feature, "review.html", transaction);
            await transaction.RollbackAsync();
        }

        (await Tokens.FindAsync(TransferKind.DesignUpload, token)).ShouldNotBeNull();
    }
}
