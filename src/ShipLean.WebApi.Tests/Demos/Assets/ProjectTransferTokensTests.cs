using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Demos.Assets;

// The links to a project's file (a demo asset): found by their own kind only, dead when they expire, are spent or lose their user or authorization, and an upload link
// is spent once and given back. Each test that changes a user uses one of its own, because the class shares one database.
[TestFixture]
public class ProjectTransferTokensTests : McpFixture
{
    private static readonly TimeSpan Day = TimeSpan.FromHours(24);

    private static readonly DemoAssetDraft NewDraft = new(null, new DemoAssetFields("Cinematic Build", DemoAssetKind.Music, "Good under a voice.", null));

    protected override bool WithProbeTools => false;

    private async Task<T> WithAsync<T>(Func<ITransferTokens, IProjectTransferTokens, Task<T>> action)
    {
        using var scope = Host.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<ITransferTokens>(), scope.ServiceProvider.GetRequiredService<IProjectTransferTokens>());
    }

    private Task<IssuedTransfer> IssueAsync(NewProjectTransfer transfer) => WithAsync((_, project) => project.IssueAsync(transfer));

    private Task<ProjectTransferGrant?> FindAsync(ProjectTransferKind kind, string token) => WithAsync((_, project) => project.FindAsync(kind, token));

    private NewProjectTransfer Download(Guid user, Guid? authorization = null, TimeSpan? lifetime = null)
        => new(ProjectTransferKind.DemoAsset, SeedIds.Projects.Ship, _attachment, null, "asset-1.mp3", "audio/mpeg", user, authorization, "ShipLean", lifetime);

    private Guid _attachment;

    [OneTimeSetUp]
    public async Task ArrangeAttachmentAsync() => _attachment = await AttachmentAsync();

    private static NewProjectTransfer Upload(Guid user, DemoAssetDraft? draft = null, TimeSpan? lifetime = null)
        => new(ProjectTransferKind.DemoAssetUpload, SeedIds.Projects.Ship, null, draft ?? NewDraft, "asset-1.mp3", "audio/mpeg", user, null, "ShipLean", lifetime);

    private async Task<Guid> AttachmentAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        var (_, attachmentId) = await new DemoAssetBuilder(SeedIds.Projects.Ship).WithName($"Link {Guid.NewGuid():N}").InsertAsync(connection, Host.Services.GetRequiredService<ShipLean.Contracts.Blobs.IBlobStore>());
        return attachmentId;
    }

    [Test]
    public async Task Find_WhenADownloadLinkIsIssued_ShouldCarryItsFile()
    {
        var attachment = await AttachmentAsync();
        var transfer = Download(SeedIds.Users.Joel, lifetime: Day) with { AttachmentId = attachment };

        var issued = await IssueAsync(transfer);

        var grant = await FindAsync(ProjectTransferKind.DemoAsset, issued.Token);
        grant.ShouldNotBeNull();
        (grant with { ExpiresAt = default }).ShouldBe(new ProjectTransferGrant(ProjectTransferKind.DemoAsset, SeedIds.Projects.Ship, attachment, null, "asset-1.mp3", "audio/mpeg", SeedIds.Users.Joel, "ShipLean", default));
        grant.ExpiresAt.ShouldBe(issued.ExpiresAt, TimeSpan.FromMilliseconds(1));
    }

    [Test]
    public async Task Find_WhenAnEditLeavesFieldsOut_ShouldCarryWhichOnes()
    {
        var left = DemoAssetDraft.Left.Name | DemoAssetDraft.Left.WhenToUse;
        var edit = new DemoAssetDraft(Guid.NewGuid(), new DemoAssetFields("Logo", DemoAssetKind.Logo, null, "Ours"), left);

        var issued = await IssueAsync(Upload(SeedIds.Users.Joel, edit));

        (await FindAsync(ProjectTransferKind.DemoAssetUpload, issued.Token))!.Draft.ShouldBe(edit);
    }

    [Test]
    public async Task Find_WhenTheStoredDraftHasNoLeftOut_ShouldReadItAsNoneLeftOut()
    {
        var issued = await IssueAsync(Upload(SeedIds.Users.Joel, NewDraft));
        await using (var connection = await OpenDatabaseAsync())
        {
            // A link made before LeftOut existed.
            await connection.ExecuteAsync(
                "UPDATE transfer_token SET asset_draft = asset_draft - 'leftOut' WHERE token_hash = sha256(convert_to(@token, 'UTF8'))", new { token = issued.Token });
            (await connection.ExecuteScalarAsync<bool>(
                "SELECT NOT asset_draft ? 'leftOut' FROM transfer_token WHERE token_hash = sha256(convert_to(@token, 'UTF8'))", new { token = issued.Token })).ShouldBeTrue();
        }

        (await FindAsync(ProjectTransferKind.DemoAssetUpload, issued.Token))!.Draft.ShouldBe(NewDraft);
    }

    [Test]
    public async Task Find_WhenAnUploadLinkIsIssued_ShouldCarryItsDraft()
    {
        var edit = new DemoAssetDraft(Guid.NewGuid(), new DemoAssetFields("Logo", DemoAssetKind.Logo, null, "Ours"));

        var added = await IssueAsync(Upload(SeedIds.Users.Joel));
        var edited = await IssueAsync(Upload(SeedIds.Users.Joel, edit));

        (await FindAsync(ProjectTransferKind.DemoAssetUpload, added.Token))!.Draft.ShouldBe(NewDraft);
        (await FindAsync(ProjectTransferKind.DemoAssetUpload, edited.Token))!.Draft.ShouldBe(edit);
    }

    [Test]
    public async Task Find_WhenTheLinkIsOfAnotherKind_ShouldBeNullBothWays()
    {
        var project = await IssueAsync(Download(SeedIds.Users.Joel, lifetime: Day));
        var item = await ItemAsync();
        var workItem = await WithAsync((tokens, _) => tokens.IssueAsync(new NewTransfer(TransferKind.Demo, item, null, "n", "video/mp4", SeedIds.Users.Joel, null, "ShipLean", Day)));

        var projectAsOthers = new List<TransferGrant?>();
        foreach (var kind in Enum.GetValues<TransferKind>())
        {
            projectAsOthers.Add(await WithAsync((tokens, _) => tokens.FindAsync(kind, project.Token)));
        }

        projectAsOthers.ShouldAllBe(grant => grant == null);
        (await FindAsync(ProjectTransferKind.DemoAsset, project.Token)).ShouldNotBeNull();
        (await FindAsync(ProjectTransferKind.DemoAsset, workItem.Token)).ShouldBeNull();
        (await FindAsync(ProjectTransferKind.DemoAssetUpload, workItem.Token)).ShouldBeNull();
        (await WithAsync((tokens, _) => tokens.FindAsync(TransferKind.Demo, workItem.Token))).ShouldNotBeNull();

        var upload = await IssueAsync(Upload(SeedIds.Users.Joel, lifetime: Day));
        (await FindAsync(ProjectTransferKind.DemoAssetUpload, upload.Token)).ShouldNotBeNull();
        (await FindAsync(ProjectTransferKind.DemoAsset, upload.Token)).ShouldBeNull();
        (await FindAsync(ProjectTransferKind.DemoAssetUpload, project.Token)).ShouldBeNull();
    }

    [Test]
    public async Task Find_WhenTheLinkExpired_ShouldBeNull()
    {
        var live = await IssueAsync(Download(SeedIds.Users.Joel, lifetime: Day));
        var expired = await IssueAsync(Download(SeedIds.Users.Joel, lifetime: TimeSpan.FromSeconds(-1)));

        (await FindAsync(ProjectTransferKind.DemoAsset, live.Token)).ShouldNotBeNull();
        (await FindAsync(ProjectTransferKind.DemoAsset, expired.Token)).ShouldBeNull();
    }

    [Test]
    public async Task Find_WhenTheUserIsDisabled_ShouldBeNull()
    {
        var issued = await IssueAsync(Download(SeedIds.Users.Ravi, lifetime: Day));
        (await FindAsync(ProjectTransferKind.DemoAsset, issued.Token)).ShouldNotBeNull();

        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE app_user SET disabled_at = now() WHERE id = @user", new { user = SeedIds.Users.Ravi });

        (await FindAsync(ProjectTransferKind.DemoAsset, issued.Token)).ShouldBeNull();
    }

    [Test]
    public async Task Find_WhenTheAuthorizationIsRevoked_ShouldBeNull()
    {
        await TokenAsync(TestUser.Joel, ReadWrite);
        await using var connection = await OpenDatabaseAsync();
        var authorization = await connection.QueryFirstAsync<Guid>("SELECT id FROM oauth_authorization WHERE user_id = @user AND revoked_at IS NULL ORDER BY created_at DESC LIMIT 1", new { user = SeedIds.Users.Joel });
        var issued = await IssueAsync(Download(SeedIds.Users.Joel, authorization, Day));
        (await FindAsync(ProjectTransferKind.DemoAsset, issued.Token)).ShouldNotBeNull();

        await connection.ExecuteAsync("UPDATE oauth_authorization SET revoked_at = now() WHERE id = @authorization", new { authorization });

        (await FindAsync(ProjectTransferKind.DemoAsset, issued.Token)).ShouldBeNull();
    }

    [Test]
    public async Task Find_WhenTheUsersSecurityStampChanged_ShouldBeNullForAnAuthorizedLink()
    {
        await TokenAsync(TestUser.Priya, ReadWrite);
        await using var connection = await OpenDatabaseAsync();
        var authorization = await connection.QueryFirstAsync<Guid>("SELECT id FROM oauth_authorization WHERE user_id = @user AND revoked_at IS NULL ORDER BY created_at DESC LIMIT 1", new { user = SeedIds.Users.Priya });
        var issued = await IssueAsync(Download(SeedIds.Users.Priya, authorization, Day));
        (await FindAsync(ProjectTransferKind.DemoAsset, issued.Token)).ShouldNotBeNull();

        await connection.ExecuteAsync("UPDATE app_user SET security_stamp = 'changed-stamp' WHERE id = @user", new { user = SeedIds.Users.Priya });

        (await FindAsync(ProjectTransferKind.DemoAsset, issued.Token)).ShouldBeNull();
    }

    [Test]
    public async Task Claim_WhenAnUploadLinkIsUsedTwice_ShouldSucceedOnceAndBeGivenBack()
    {
        var token = (await IssueAsync(Upload(SeedIds.Users.Joel, lifetime: Day))).Token;

        var first = await WithAsync((tokens, _) => tokens.ClaimAsync(token));
        var second = await WithAsync((tokens, _) => tokens.ClaimAsync(token));
        var foundSpent = await FindAsync(ProjectTransferKind.DemoAssetUpload, token);
        await WithAsync(async (tokens, _) =>
        {
            await tokens.ReleaseAsync(token);
            return 0;
        });
        var foundGivenBack = await FindAsync(ProjectTransferKind.DemoAssetUpload, token);
        var claimedAgain = await WithAsync((tokens, _) => tokens.ClaimAsync(token));

        (first, second, claimedAgain).ShouldBe((true, false, true));
        foundSpent.ShouldBeNull();
        foundGivenBack.ShouldNotBeNull();
    }

    [Test]
    public async Task Claim_WhenADownloadLinkIsUsed_ShouldNeverSpendIt()
    {
        var token = (await IssueAsync(Download(SeedIds.Users.Joel, lifetime: Day))).Token;

        var claimed = await WithAsync((tokens, _) => tokens.ClaimAsync(token));

        claimed.ShouldBeFalse();
        (await FindAsync(ProjectTransferKind.DemoAsset, token)).ShouldNotBeNull();
    }

    [Test]
    public async Task Issue_WhenTheTransactionRollsBack_ShouldLeaveNoLink()
    {
        await using var connection = await OpenDatabaseAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var issued = await WithAsync((_, project) => project.IssueAsync(Download(SeedIds.Users.Joel, lifetime: Day), transaction));
        await transaction.RollbackAsync();

        (await FindAsync(ProjectTransferKind.DemoAsset, issued.Token)).ShouldBeNull();
    }

    [Test]
    public async Task Issue_WhenAnUploadLinkHasNoDraft_ShouldBeRefusedByTheTable()
    {
        var withoutDraft = Upload(SeedIds.Users.Joel) with { Draft = null };

        var failure = await Should.ThrowAsync<PostgresException>(() => IssueAsync(withoutDraft));

        failure.ConstraintName.ShouldBe("ck_transfer_token_asset");
    }

    [Test]
    public async Task Issue_WhenADownloadLinkHasNoFile_ShouldBeRefusedByTheTable()
    {
        var withoutFile = Download(SeedIds.Users.Joel) with { AttachmentId = null };

        var failure = await Should.ThrowAsync<PostgresException>(() => IssueAsync(withoutFile));

        failure.ConstraintName.ShouldBe("ck_transfer_token_asset");
    }

    private async Task<Guid> ItemAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        return await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("task").WithTitle("Project token").InsertAsync(connection);
    }
}
