using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport.Demos;

namespace ShipLean.UnitTest.Demos.Assets;

// The double keeps contract C2: an asset's last added file is its current one, and a replaced or removed file is a 404 both ways.
[TestFixture]
public class FakeDemoAssetFilesTests
{
    private static readonly Guid Project = Guid.NewGuid();

    private static readonly Guid Asset = Guid.NewGuid();

    private static readonly Guid OldFile = Guid.NewGuid();

    private static readonly Guid NewFile = Guid.NewGuid();

    private static async Task<ApiException> RefusalAsync(Func<Task<DemoAssetContent>> open)
        => await Should.ThrowAsync<ApiException>(async () => await open());

    private static FakeDemoAssetFiles WithReplacedFile()
    {
        var files = new FakeDemoAssetFiles();
        files.Add(Project, Asset, OldFile, "old.mp3", "audio/mpeg", [1]);
        files.Add(Project, Asset, NewFile, "new.mp3", "audio/mpeg", [2, 3]);
        return files;
    }

    [Test]
    public async Task Open_WhenTheFileWasReplaced_ShouldOpenTheNewFileBothWays()
    {
        var files = WithReplacedFile();

        var current = await files.OpenAsync(Project, Asset);
        var exact = await files.OpenExactAsync(Project, NewFile);

        (current.AttachmentId, current.FileName, exact.AttachmentId).ShouldBe((NewFile, "new.mp3", NewFile));
    }

    [Test]
    public async Task OpenExact_WhenTheFileWasReplaced_ShouldBeNotFoundForTheOldFile()
    {
        var files = WithReplacedFile();

        var refusal = await RefusalAsync(() => files.OpenExactAsync(Project, OldFile));

        refusal.Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Open_WhenTheAssetWasRemoved_ShouldBeNotFoundBothWays()
    {
        var files = WithReplacedFile();
        (await files.OpenAsync(Project, Asset)).AttachmentId.ShouldBe(NewFile);

        files.Remove(Project, Asset);

        var byAsset = await RefusalAsync(() => files.OpenAsync(Project, Asset));
        var byFile = await RefusalAsync(() => files.OpenExactAsync(Project, NewFile));
        (byAsset.Code, byFile.Code).ShouldBe((ApiErrorCodes.NotFound, ApiErrorCodes.NotFound));
    }

    [Test]
    public async Task Open_WhenTheAssetIsAnotherProjects_ShouldBeNotFoundBothWays()
    {
        var files = WithReplacedFile();
        var other = Guid.NewGuid();

        var byAsset = await RefusalAsync(() => files.OpenAsync(other, Asset));
        var byFile = await RefusalAsync(() => files.OpenExactAsync(other, NewFile));

        (byAsset.Code, byFile.Code).ShouldBe((ApiErrorCodes.NotFound, ApiErrorCodes.NotFound));
    }

    [Test]
    public async Task Open_WhenAskedTwice_ShouldGiveANewStreamEachTime()
    {
        var files = WithReplacedFile();

        await using var first = (await files.OpenAsync(Project, Asset)).Content;
        await using var second = (await files.OpenAsync(Project, Asset)).Content;

        (first.Length, ReferenceEquals(first, second)).ShouldBe((2L, false));
    }
}
