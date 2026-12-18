using ShipLean.Contracts.TaskChanges;
using ShipLean.TestSupport.TaskChanges;

namespace ShipLean.WebApi.Tests.TaskChanges.Fakes;

// The fake code host over the real git patches in TestSupport/TaskChanges/repos.
[TestFixture]
public class FakeCodeHostTests
{
    private readonly FakeCodeHost _host = new();

    [Test]
    public async Task FakeCodeHost_WhenShortSha_ShouldResolveFullSha()
    {
        var read = await _host.ReadCommitAsync(FakeCodeHost.StorefrontRepo, FakeCodeHost.Shas.Second[..7]);

        read.Status.ShouldBe(CommitReadStatus.Found);
        read.Meta!.Sha.ShouldBe(FakeCodeHost.Shas.Second);
        read.Meta.ParentShas.ShouldBe([FakeCodeHost.Shas.First]);
        read.Meta.Subject.ShouldBe("Rename cart to basket");
        read.Meta.Paths.ShouldBe(["src/basket.ts", "src/checkout.ts"]);
        (await _host.ReadPatchAsync(FakeCodeHost.StorefrontRepo, FakeCodeHost.Shas.Second[..7])).UnifiedDiff!.ShouldContain("rename from src/cart.ts");
    }

    [Test]
    public async Task FakeCodeHost_WhenRepoUnreadable_ShouldReturnUnreadable()
    {
        var read = await _host.ReadCommitAsync(FakeCodeHost.SecretRepo, FakeCodeHost.Shas.First);
        var patch = await _host.ReadPatchAsync(FakeCodeHost.SecretRepo, FakeCodeHost.Shas.First);

        read.Status.ShouldBe(CommitReadStatus.Unreadable);
        read.HttpStatus.ShouldBe(403);
        patch.Status.ShouldBe(CommitReadStatus.Unreadable);
        patch.UnifiedDiff.ShouldBeNull();
    }

    [Test]
    public async Task FakeCodeHost_WhenCommitMissing_ShouldReturnMissing()
    {
        var read = await _host.ReadCommitAsync(FakeCodeHost.StorefrontRepo, FakeCodeHost.Shas.Missing);
        var patch = await _host.ReadPatchAsync(FakeCodeHost.StorefrontRepo, FakeCodeHost.Shas.Missing);

        read.Status.ShouldBe(CommitReadStatus.Missing);
        read.Meta.ShouldBeNull();
        patch.Status.ShouldBe(CommitReadStatus.Missing);
    }

    [Test]
    public async Task FakeCodeHost_WhenRange_ShouldReturnCombinedPatch()
    {
        var range = await _host.ReadRangePatchAsync(FakeCodeHost.StorefrontRepo, FakeCodeHost.Shas.First, FakeCodeHost.Shas.Third);

        range.Status.ShouldBe(CommitReadStatus.Found);
        range.UnifiedDiff!.ShouldContain("rename from src/cart.ts");
        range.UnifiedDiff!.ShouldContain("+export const discount = 0;");
        range.UnifiedDiff!.ShouldNotContain("Docs for contributors");
    }

    [Test]
    public async Task FakeCodeHost_WhenRootCommit_ShouldHaveNoParents()
    {
        var read = await _host.ReadCommitAsync(FakeCodeHost.StorefrontRepo, FakeCodeHost.Shas.Root);
        var other = await _host.ReadCommitAsync(FakeCodeHost.StorefrontRepo, FakeCodeHost.Shas.OtherBranch);
        var payments = await _host.ReadCommitAsync(FakeCodeHost.Payments, FakeCodeHost.Shas.PaymentsOnly);

        read.Meta!.ParentShas.ShouldBeEmpty();
        other.Meta!.ParentShas.ShouldBe([FakeCodeHost.Shas.First]);
        payments.Status.ShouldBe(CommitReadStatus.Found);
    }

    [Test]
    public async Task FakeCodeHost_WhenAuroraHeadRead_ShouldReturnItsHead()
    {
        var head = await _host.ReadHeadAsync(FakeCodeHost.Aurora, "main");
        var other = await _host.ReadHeadAsync(FakeCodeHost.Aurora, "feature");

        head.Status.ShouldBe(CommitReadStatus.Found);
        head.Sha.ShouldBe("a0b1c2d3e4f5061728394a5b6c7d8e9f01234567");
        head.CommittedAt.ShouldBe(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
        other.Status.ShouldBe(CommitReadStatus.Missing);
    }

    [Test]
    public async Task FakeCodeHost_WhenAuroraTreeRead_ShouldListItsFilesByHeadShaAndByMain()
    {
        var head = await _host.ReadHeadAsync(FakeCodeHost.Aurora, "main");

        var tree = await _host.ReadTreeAsync(FakeCodeHost.Aurora, head.Sha!);
        var byMain = await _host.ReadTreeAsync(FakeCodeHost.Aurora, "main");

        tree.Status.ShouldBe(CommitReadStatus.Found);
        tree.Paths.ShouldBe(byMain.Paths);
        tree.Paths.ShouldBe(
        [
            "AGENTS.md",
            "design/README.md",
            "design/design-system.json",
            "design/logo/favicon.svg",
            "design/logo/lockup-dark.svg",
            "design/logo/lockup-light.svg",
            "design/logo/mark-dark.svg",
            "design/logo/mark.svg",
            "design/logo/mono.svg",
            "design/screens/home-dark.png",
            "design/screens/home-light.png",
            "design/tokens.css",
        ]);
        (await _host.ReadTreeAsync(FakeCodeHost.Aurora, FakeCodeHost.Shas.Missing)).Status.ShouldBe(CommitReadStatus.Missing);
    }

    [Test]
    public async Task FakeCodeHost_WhenAuroraFileReadBySha_ShouldReadTheMainFile()
    {
        var head = await _host.ReadHeadAsync(FakeCodeHost.Aurora, "main");

        var manifest = await _host.ReadFileAsync(FakeCodeHost.Aurora, head.Sha!, "design/design-system.json");

        manifest.Status.ShouldBe(CommitReadStatus.Found);
        manifest.Text!.ShouldContain("\"name\": \"Aurora\"");
    }

    [Test]
    public async Task FakeCodeHost_WhenStorefrontAndUnreadableRepos_ShouldAnswerHeadAndTree()
    {
        var head = await _host.ReadHeadAsync(FakeCodeHost.StorefrontRepo, "main");
        var tree = await _host.ReadTreeAsync(FakeCodeHost.StorefrontRepo, "main");

        head.Sha.ShouldBe(FakeCodeHost.Shas.Third);
        tree.Paths.ShouldBe(["design/screens/board.html", "web/src/shoot.tsx"]);
        (await _host.ReadHeadAsync(FakeCodeHost.SecretRepo, "main")).Status.ShouldBe(CommitReadStatus.Unreadable);
        (await _host.ReadTreeAsync(FakeCodeHost.SecretRepo, "main")).Status.ShouldBe(CommitReadStatus.Unreadable);
    }
}
