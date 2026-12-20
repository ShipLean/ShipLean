using System.Net;
using Dapper;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Demos.Assets;

// The page's add, edit, replace, remove and restore over HTTP, as a seeded admin (Joel) and member (Priya) of SHIP. Each write answers the whole list.
// Tests of one fixture share SHIP and its live names, so each names its assets with a stem of its own.
[TestFixture]
public class DemoAssetWriteTests : DemoAssetWriteFixtureTests
{
    private static Guid FileIdOf(DemoAssetDto asset) => Guid.Parse(asset.ContentUrl[(asset.ContentUrl.IndexOf("?v=", StringComparison.Ordinal) + 3)..]);

    private async Task<DemoAssetDto> AddOneAsync(string name, FilePart? file = null, string kind = "music")
    {
        var list = await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name, kind), file ?? Mp3()));
        return list.Assets.Single(a => a.Name == name);
    }

    private async Task<(bool Archived, string StorageRef)> FileRowAsync(Guid fileId)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<(bool Archived, string StorageRef)>(
            "SELECT archived_at IS NOT NULL, storage_ref FROM attachment WHERE id = @fileId", new { fileId });
    }

    private async Task<bool> AssetArchivedAsync(Guid assetId)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<bool>("SELECT archived_at IS NOT NULL FROM demo_asset WHERE id = @assetId", new { assetId });
    }

    [Test]
    public async Task Add_WhenAnAdminSendsFieldsAndFile_ShouldAnswerTheListWithTheAssetAndStoreTheBytes()
    {
        var name = UniqueName("Add happy");
        var response = await AddAsync(TestUser.Joel, Fields(name, "music", "  Calm bed.  ", " Licence A "), Mp3(9, 8, 7));

        var list = await ReadListAsync(response);

        var asset = list.Assets.Single(a => a.Name == name);
        asset.Kind.ShouldBe(DemoAssetKind.Music);
        asset.WhenToUse.ShouldBe("Calm bed.");
        asset.Source.ShouldBe("Licence A");
        asset.FileName.ShouldBe("track.mp3");
        asset.ContentType.ShouldBe("audio/mpeg");
        asset.SizeBytes.ShouldBe(3);
        asset.Preview.ShouldBe(DemoAssetPreview.Audio);
        var (_, storageRef) = await FileRowAsync(FileIdOf(asset));
        var blob = await Memory.GetAsync(storageRef, CancellationToken.None);
        using var copy = new MemoryStream();
        await blob!.Content.CopyToAsync(copy);
        copy.ToArray().ShouldBe([9, 8, 7]);
    }

    [Test]
    public async Task Add_WhenEmptyNotesAreSent_ShouldStoreNull()
    {
        var name = UniqueName("Add empty notes");

        var asset = await AddOneAsync(name);

        asset.WhenToUse.ShouldBeNull();
        asset.Source.ShouldBeNull();
    }

    [Test]
    public async Task Add_WhenAMemberSends_ShouldBeForbiddenAndStoreNothing()
    {
        var name = UniqueName("Add member");
        var before = Memory.Keys.Count();

        var response = await AddAsync(TestUser.Priya, Fields(name), Mp3());

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ListAsync()).Assets.Any(a => a.Name == name).ShouldBeFalse();
        Memory.Keys.Count().ShouldBe(before);
    }

    [Test]
    public async Task Add_WhenAnAdminSends_ShouldStoreBytes()
    {
        var before = Memory.Keys.Count();

        await AddOneAsync(UniqueName("Add stores"));

        Memory.Keys.Count().ShouldBe(before + 1);
    }

    [Test]
    public async Task Edit_WhenNoFileIsSent_ShouldChangeTheFieldsAndKeepTheFile()
    {
        var asset = await AddOneAsync(UniqueName("Edit keep"));
        var renamed = UniqueName("Edit renamed");

        var list = await ReadListAsync(await EditAsync(TestUser.Joel, asset.Id, Fields(renamed, "logo", "Use it.", string.Empty), null));

        var edited = list.Assets.Single(a => a.Id == asset.Id);
        edited.Name.ShouldBe(renamed);
        edited.Kind.ShouldBe(DemoAssetKind.Logo);
        edited.WhenToUse.ShouldBe("Use it.");
        edited.ContentUrl.ShouldBe(asset.ContentUrl);
    }

    [Test]
    public async Task Edit_WhenAnEmptyNoteIsSent_ShouldClearTheNote()
    {
        var asset = await AddOneAsync(UniqueName("Edit clear"));
        await ReadListAsync(await EditAsync(TestUser.Joel, asset.Id, Fields(asset.Name, "music", "A note.", "A source."), null));

        var list = await ReadListAsync(await EditAsync(TestUser.Joel, asset.Id, Fields(asset.Name), null));

        var edited = list.Assets.Single(a => a.Id == asset.Id);
        edited.WhenToUse.ShouldBeNull();
        edited.Source.ShouldBeNull();
    }

    [Test]
    public async Task Edit_WhenAFileIsSent_ShouldPointTheAssetAtTheNewFileAndArchiveTheOldRow()
    {
        var asset = await AddOneAsync(UniqueName("Edit replace"));

        var list = await ReadListAsync(await EditAsync(TestUser.Joel, asset.Id, Fields(asset.Name), new FilePart("better.wav", "audio/wav", [5, 5, 5, 5])));

        var replaced = list.Assets.Single(a => a.Id == asset.Id);
        replaced.FileName.ShouldBe("better.wav");
        replaced.SizeBytes.ShouldBe(4);
        FileIdOf(replaced).ShouldNotBe(FileIdOf(asset));
        (await FileRowAsync(FileIdOf(asset))).Archived.ShouldBeTrue();
        (await FileRowAsync(FileIdOf(replaced))).Archived.ShouldBeFalse();
    }

    [Test]
    public async Task Edit_WhenAMemberSends_ShouldBeForbiddenAndChangeNothing()
    {
        var asset = await AddOneAsync(UniqueName("Edit member"));

        var response = await EditAsync(TestUser.Priya, asset.Id, Fields(UniqueName("Edit member new")), null);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ListAsync()).Assets.Single(a => a.Id == asset.Id).Name.ShouldBe(asset.Name);
    }

    [Test]
    public async Task Remove_WhenAnAdminRemoves_ShouldDropTheAssetFromTheListAndArchiveItsFile()
    {
        var asset = await AddOneAsync(UniqueName("Remove"));

        var list = await ReadListAsync(await SendAsync(TestUser.Joel, HttpMethod.Delete, AssetsPath(null, asset.Id)));

        list.Assets.Any(a => a.Id == asset.Id).ShouldBeFalse();
        (await AssetArchivedAsync(asset.Id)).ShouldBeTrue();
        (await FileRowAsync(FileIdOf(asset))).Archived.ShouldBeTrue();
    }

    [Test]
    public async Task Remove_WhenAMemberRemoves_ShouldBeForbiddenAndKeepTheAsset()
    {
        var asset = await AddOneAsync(UniqueName("Remove member"));

        var response = await SendAsync(TestUser.Priya, HttpMethod.Delete, AssetsPath(null, asset.Id));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await AssetArchivedAsync(asset.Id)).ShouldBeFalse();
    }

    [Test]
    public async Task Restore_WhenTheAssetWasRemoved_ShouldBringBackTheAssetAndItsFile()
    {
        var asset = await AddOneAsync(UniqueName("Restore"));
        await ReadListAsync(await SendAsync(TestUser.Joel, HttpMethod.Delete, AssetsPath(null, asset.Id)));

        var list = await ReadListAsync(await SendAsync(TestUser.Joel, HttpMethod.Post, AssetsPath(null, asset.Id, "restore")));

        list.Assets.Single(a => a.Id == asset.Id).ContentUrl.ShouldBe(asset.ContentUrl);
        (await AssetArchivedAsync(asset.Id)).ShouldBeFalse();
        (await FileRowAsync(FileIdOf(asset))).Archived.ShouldBeFalse();
    }

    [Test]
    public async Task Restore_WhenTheAssetIsLive_ShouldChangeNothing()
    {
        var asset = await AddOneAsync(UniqueName("Restore live"));
        await using var connection = await OpenDatabaseAsync();
        var before = await connection.QuerySingleAsync<DateTimeOffset>("SELECT updated_at FROM demo_asset WHERE id = @id", new { id = asset.Id });

        var list = await ReadListAsync(await SendAsync(TestUser.Joel, HttpMethod.Post, AssetsPath(null, asset.Id, "restore")));

        list.Assets.Single(a => a.Id == asset.Id).ShouldBe(asset);
        (await connection.QuerySingleAsync<DateTimeOffset>("SELECT updated_at FROM demo_asset WHERE id = @id", new { id = asset.Id })).ShouldBe(before);
    }

    [Test]
    public async Task Restore_WhenTheNameWasTakenSince_ShouldConflictAndStayRemoved()
    {
        var name = UniqueName("Restore taken");
        var asset = await AddOneAsync(name);
        await ReadListAsync(await SendAsync(TestUser.Joel, HttpMethod.Delete, AssetsPath(null, asset.Id)));
        await AddOneAsync(name.ToUpperInvariant());

        var refusal = await RefusalOfAsync(await SendAsync(TestUser.Joel, HttpMethod.Post, AssetsPath(null, asset.Id, "restore")), HttpStatusCode.Conflict);

        refusal.Code.ShouldBe("conflict");
        refusal.Field.ShouldBe("name");
        refusal.Error.ShouldBe("This project already has an asset with that name. Choose another name, or replace its file instead.");
        (await AssetArchivedAsync(asset.Id)).ShouldBeTrue();
    }

    [Test]
    public async Task Restore_WhenTheBytesWereDeleted_ShouldBeNotFoundAndStayRemoved()
    {
        var asset = await AddOneAsync(UniqueName("Restore deleted"), new FilePart("clip.mp4", "video/mp4", [1, 2, 3]), "clip");
        await ReadListAsync(await SendAsync(TestUser.Joel, HttpMethod.Delete, AssetsPath(null, asset.Id)));
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync("UPDATE attachment SET blob_deleted_at = now() WHERE id = @id", new { id = FileIdOf(asset) });
        }

        var refusal = await RefusalOfAsync(await SendAsync(TestUser.Joel, HttpMethod.Post, AssetsPath(null, asset.Id, "restore")), HttpStatusCode.NotFound);

        refusal.Code.ShouldBe("not_found");
        refusal.Error.ShouldBe("That file has been deleted, so it can't be restored.");
        (await AssetArchivedAsync(asset.Id)).ShouldBeTrue();
    }

    [Test]
    public async Task Restore_WhenAMemberRestores_ShouldBeForbidden()
    {
        var asset = await AddOneAsync(UniqueName("Restore member"));
        await ReadListAsync(await SendAsync(TestUser.Joel, HttpMethod.Delete, AssetsPath(null, asset.Id)));

        var response = await SendAsync(TestUser.Priya, HttpMethod.Post, AssetsPath(null, asset.Id, "restore"));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await AssetArchivedAsync(asset.Id)).ShouldBeTrue();
    }

    [Test]
    public async Task Add_WhenTheNameDiffersOnlyInLetterCase_ShouldConflict()
    {
        var name = UniqueName("Case name");
        await AddOneAsync(name);
        var before = Memory.Keys.Count();

        var refusal = await RefusalOfAsync(await AddAsync(TestUser.Joel, Fields(name.ToUpperInvariant()), Mp3()), HttpStatusCode.Conflict);

        refusal.Code.ShouldBe("conflict");
        refusal.Field.ShouldBe("name");
        refusal.Error.ShouldBe("This project already has an asset with that name. Choose another name, or replace its file instead.");
        Memory.Keys.Count().ShouldBe(before);
    }

    [Test]
    public async Task Add_WhenTheOtherAssetOfThatNameWasRemoved_ShouldSaveIt()
    {
        var name = UniqueName("Free again");
        var first = await AddOneAsync(name);
        await ReadListAsync(await SendAsync(TestUser.Joel, HttpMethod.Delete, AssetsPath(null, first.Id)));

        var list = await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name.ToUpperInvariant()), Mp3()));

        list.Assets.Count(a => a.Name == name.ToUpperInvariant()).ShouldBe(1);
    }

    [Test]
    public async Task Edit_WhenRenamedToAnotherLiveName_ShouldConflict()
    {
        var other = await AddOneAsync(UniqueName("Edit other"));
        var asset = await AddOneAsync(UniqueName("Edit clash"));

        var refusal = await RefusalOfAsync(await EditAsync(TestUser.Joel, asset.Id, Fields(other.Name.ToLowerInvariant()), null), HttpStatusCode.Conflict);

        refusal.Field.ShouldBe("name");
        (await ListAsync()).Assets.Single(a => a.Id == asset.Id).Name.ShouldBe(asset.Name);
    }

    [Test]
    public async Task Edit_WhenOnlyTheLetterCaseOfItsOwnNameChanges_ShouldSave()
    {
        var asset = await AddOneAsync(UniqueName("Edit own case"));

        var list = await ReadListAsync(await EditAsync(TestUser.Joel, asset.Id, Fields(asset.Name.ToUpperInvariant()), null));

        list.Assets.Single(a => a.Id == asset.Id).Name.ShouldBe(asset.Name.ToUpperInvariant());
    }

    [Test]
    public async Task Edit_WhenTheNameIsTakenAndAFileIsSent_ShouldKeepTheOldFileLiveAndStoreNothing()
    {
        var other = await AddOneAsync(UniqueName("Edit rollback other"));
        var asset = await AddOneAsync(UniqueName("Edit rollback"));
        var before = Memory.Keys.Count();

        await RefusalOfAsync(await EditAsync(TestUser.Joel, asset.Id, Fields(other.Name), Mp3(4, 4)), HttpStatusCode.Conflict);

        (await FileRowAsync(FileIdOf(asset))).Archived.ShouldBeFalse();
        Memory.Keys.Count().ShouldBe(before);
    }
}
