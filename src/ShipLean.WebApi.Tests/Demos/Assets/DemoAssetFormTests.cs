using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Demos.Assets;

// Every refusal of the page's form, with its code, field and message, and each limit just inside and just outside. The file limit is set to 1 MiB so a test can send one.
[TestFixture]
public class DemoAssetFormTests : DemoAssetWriteFixtureTests
{
    private const int FileLimit = 1024 * 1024;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.AddSingleton(new AttachmentLimits(FileLimit));
    };

    private async Task<ShipLean.Contracts.Errors.ApiError> RefusedAddAsync(IEnumerable<Part> fields, FilePart? file, HttpStatusCode status = HttpStatusCode.BadRequest)
    {
        var before = Memory.Keys.Count();
        var refusal = await RefusalOfAsync(await AddAsync(TestUser.Joel, fields, file), status);
        Memory.Keys.Count().ShouldBe(before);
        return refusal;
    }

    private async Task<bool> SavedAsync(string name) => (await ListAsync()).Assets.Any(a => a.Name == name);

    [Test]
    public async Task Add_WhenNoFileIsSent_ShouldRefuseTheFile()
    {
        var name = UniqueName("No file");

        var refusal = await RefusedAddAsync(Fields(name), null);

        refusal.Code.ShouldBe("validation");
        refusal.Field.ShouldBe("file");
        refusal.Error.ShouldBe("Choose a file to upload.");
        (await SavedAsync(name)).ShouldBeFalse();
    }

    [Test]
    public async Task Add_WhenTheFileInputWasLeftEmpty_ShouldRefuseTheFile()
    {
        var refusal = await RefusedAddAsync(Fields(UniqueName("Empty input")), new FilePart(string.Empty, "application/octet-stream", []));

        refusal.Field.ShouldBe("file");
    }

    [Test]
    public async Task Add_WhenTheFileComesBeforeTheFields_ShouldRefuseTheName()
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent([1, 2, 3]), "file", "early.mp3");
        form.Add(new StringContent(UniqueName("Early")), "name");
        form.Add(new StringContent("music"), "kind");

        var refusal = await RefusalOfAsync(await SendAsync(TestUser.Joel, HttpMethod.Post, AssetsPath(), form), HttpStatusCode.BadRequest);

        refusal.Field.ShouldBe("name");
    }

    [Test]
    public async Task Add_WhenTheBodyIsNotAForm_ShouldRefuseTheName()
    {
        using var body = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        var refusal = await RefusalOfAsync(await SendAsync(TestUser.Joel, HttpMethod.Post, AssetsPath(), body), HttpStatusCode.BadRequest);

        refusal.Field.ShouldBe("name");
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("bad\u0001name")]
    [TestCase("tab\tname")]
    public async Task Add_WhenTheNameIsEmptyOrHoldsControlCharacters_ShouldRefuseTheName(string name)
    {
        var refusal = await RefusedAddAsync(Fields(name), Mp3());

        refusal.Code.ShouldBe("validation");
        refusal.Field.ShouldBe("name");
        refusal.Error.ShouldBe("Give the asset a name of 1 to 120 characters.");
    }

    [Test]
    public async Task Add_WhenTheNameIsOver120Characters_ShouldRefuseTheName()
    {
        var refusal = await RefusedAddAsync(Fields(new string('n', 121)), Mp3());

        refusal.Field.ShouldBe("name");
        refusal.Error.ShouldBe("Give the asset a name of 1 to 120 characters.");
    }

    [Test]
    public async Task Add_WhenTheNameIsExactly120CharactersAfterTrimming_ShouldSaveIt()
    {
        var name = new string('m', 120);

        var list = await ReadListAsync(await AddAsync(TestUser.Joel, Fields($"  {name}  "), Mp3()));

        list.Assets.Any(a => a.Name == name).ShouldBeTrue();
    }

    [TestCase("banana")]
    [TestCase("")]
    [TestCase("3")]
    [TestCase("-1")]
    [TestCase("music,voice")]
    public async Task Add_WhenTheKindIsUnknown_ShouldRefuseTheKind(string kind)
    {
        var refusal = await RefusedAddAsync(Fields(UniqueName("Bad kind"), kind), Mp3());

        refusal.Code.ShouldBe("validation");
        refusal.Field.ShouldBe("kind");
        refusal.Error.ShouldBe("Pick a kind: music, voice, logo, image, font, clip or other.");
    }

    [TestCase("music", DemoAssetKind.Music)]
    [TestCase("voice", DemoAssetKind.Voice)]
    [TestCase("logo", DemoAssetKind.Logo)]
    [TestCase("image", DemoAssetKind.Image)]
    [TestCase("font", DemoAssetKind.Font)]
    [TestCase("clip", DemoAssetKind.Clip)]
    [TestCase("other", DemoAssetKind.Other)]
    public async Task Add_WhenTheKindIsOneOfTheSeven_ShouldSaveIt(string kind, DemoAssetKind expected)
    {
        var name = UniqueName($"Kind {kind}");

        var list = await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name, kind), Mp3()));

        list.Assets.Single(a => a.Name == name).Kind.ShouldBe(expected);
    }

    [Test]
    public async Task Add_WhenTheNoteIs500Characters_ShouldSaveIt()
    {
        var name = UniqueName("Note inside");

        var list = await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name, whenToUse: new string('w', 500)), Mp3()));

        list.Assets.Single(a => a.Name == name).WhenToUse!.Length.ShouldBe(500);
    }

    [Test]
    public async Task Add_WhenTheNoteIs501Characters_ShouldRefuseTheNote()
    {
        var refusal = await RefusedAddAsync(Fields(UniqueName("Note outside"), whenToUse: new string('w', 501)), Mp3());

        refusal.Field.ShouldBe("whenToUse");
        refusal.Error.ShouldBe("When to use it can be at most 500 characters.");
    }

    [Test]
    public async Task Add_WhenTheSourceIs300Characters_ShouldSaveIt()
    {
        var name = UniqueName("Source inside");

        var list = await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name, source: new string('s', 300)), Mp3()));

        list.Assets.Single(a => a.Name == name).Source!.Length.ShouldBe(300);
    }

    [Test]
    public async Task Add_WhenTheSourceIs301Characters_ShouldRefuseTheSource()
    {
        var refusal = await RefusedAddAsync(Fields(UniqueName("Source outside"), source: new string('s', 301)), Mp3());

        refusal.Field.ShouldBe("source");
        refusal.Error.ShouldBe("Source and licence can be at most 300 characters.");
    }

    [Test]
    public async Task Add_WhenATextPartIsOver4Kilobytes_ShouldRefuseItAsItsField()
    {
        var refusal = await RefusedAddAsync(Fields(UniqueName("Long part"), whenToUse: new string('w', 5000)), Mp3());

        refusal.Field.ShouldBe("whenToUse");
    }

    [Test]
    public async Task Add_WhenAFieldIsRefusedAndTheFormHoldsABigFile_ShouldStillAnswerWithTheMessage()
    {
        var refusal = await RefusedAddAsync(Fields(string.Empty), new FilePart("big.mp3", "audio/mpeg", new byte[FileLimit - 1024]));

        refusal.Field.ShouldBe("name");
    }

    [Test]
    public async Task Add_WhenTheNotesHoldNullCharacters_ShouldSaveThemWithoutThem()
    {
        var name = UniqueName("Null notes");

        var list = await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name, whenToUse: "  Calm\0 bed.  ", source: "Licence\0 A"), Mp3()));

        var asset = list.Assets.Single(a => a.Name == name);
        asset.WhenToUse.ShouldBe("Calm bed.");
        asset.Source.ShouldBe("Licence A");
    }

    [Test]
    public async Task Add_WhenANoteHoldsOnlyNullCharacters_ShouldStoreNull()
    {
        var name = UniqueName("Only null notes");

        var list = await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name, whenToUse: "\0\0", source: " \0 "), Mp3()));

        var asset = list.Assets.Single(a => a.Name == name);
        asset.WhenToUse.ShouldBeNull();
        asset.Source.ShouldBeNull();
    }

    [Test]
    public async Task Add_WhenTheFileIsExactlyTheLimit_ShouldSaveItAndStoreItsBytes()
    {
        var name = UniqueName("File inside");
        var before = Memory.Keys.Count();

        var list = await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name), new FilePart("full.mp3", "audio/mpeg", new byte[FileLimit])));

        list.Assets.Single(a => a.Name == name).SizeBytes.ShouldBe(FileLimit);
        list.MaxBytes.ShouldBe(FileLimit);
        Memory.Keys.Count().ShouldBe(before + 1);
    }

    [Test]
    public async Task Add_WhenTheFileIsOneByteOverTheLimit_ShouldRefuseTheFileAndKeepNothing()
    {
        var name = UniqueName("File outside");

        var refusal = await RefusedAddAsync(Fields(name), new FilePart("over.mp3", "audio/mpeg", new byte[FileLimit + 1]));

        refusal.Code.ShouldBe("validation");
        refusal.Field.ShouldBe("file");
        refusal.Error.ShouldBe("An asset can be at most 1 MB.");
        (await SavedAsync(name)).ShouldBeFalse();
    }

    [Test]
    public async Task Edit_WhenTheReplacementIsOverTheLimit_ShouldRefuseItAndKeepTheOldFile()
    {
        var name = UniqueName("Replace outside");
        var asset = (await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name), Mp3()))).Assets.Single(a => a.Name == name);
        var before = Memory.Keys.Count();

        var refusal = await RefusalOfAsync(await EditAsync(TestUser.Joel, asset.Id, Fields(name), new FilePart("over.mp3", "audio/mpeg", new byte[FileLimit + 1])), HttpStatusCode.BadRequest);

        refusal.Field.ShouldBe("file");
        (await ListAsync()).Assets.Single(a => a.Id == asset.Id).ContentUrl.ShouldBe(asset.ContentUrl);
        Memory.Keys.Count().ShouldBe(before);
    }

    [Test]
    public async Task Edit_WhenAFieldIsRefused_ShouldChangeNothing()
    {
        var name = UniqueName("Edit refused");
        var asset = (await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name), Mp3()))).Assets.Single(a => a.Name == name);

        var refusal = await RefusalOfAsync(await EditAsync(TestUser.Joel, asset.Id, Fields("renamed", "banana"), null), HttpStatusCode.BadRequest);

        refusal.Field.ShouldBe("kind");
        (await ListAsync()).Assets.Single(a => a.Id == asset.Id).ShouldBe(asset);
    }

    [Test]
    public async Task Edit_WhenTheAssetIsUnknown_ShouldBeNotFound()
    {
        var refusal = await RefusalOfAsync(await EditAsync(TestUser.Joel, Guid.NewGuid(), Fields(UniqueName("Unknown")), null), HttpStatusCode.NotFound);

        refusal.Code.ShouldBe("not_found");
        refusal.Error.ShouldBe("That asset does not exist.");
    }

    [Test]
    public async Task Edit_WhenTheAssetWasRemoved_ShouldBeNotFound()
    {
        var name = UniqueName("Edit removed");
        var asset = (await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name), Mp3()))).Assets.Single(a => a.Name == name);
        await ReadListAsync(await SendAsync(TestUser.Joel, HttpMethod.Delete, AssetsPath(null, asset.Id)));

        var refusal = await RefusalOfAsync(await EditAsync(TestUser.Joel, asset.Id, Fields(name), null), HttpStatusCode.NotFound);

        refusal.Error.ShouldBe("That asset does not exist.");
    }

    [Test]
    public async Task Remove_WhenTheAssetIsUnknown_ShouldBeNotFound()
    {
        var refusal = await RefusalOfAsync(await SendAsync(TestUser.Joel, HttpMethod.Delete, AssetsPath(null, Guid.NewGuid())), HttpStatusCode.NotFound);

        refusal.Error.ShouldBe("That asset does not exist.");
    }

    [Test]
    public async Task Remove_WhenTheAssetWasAlreadyRemoved_ShouldBeNotFound()
    {
        var name = UniqueName("Remove twice");
        var asset = (await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name), Mp3()))).Assets.Single(a => a.Name == name);
        await ReadListAsync(await SendAsync(TestUser.Joel, HttpMethod.Delete, AssetsPath(null, asset.Id)));

        var refusal = await RefusalOfAsync(await SendAsync(TestUser.Joel, HttpMethod.Delete, AssetsPath(null, asset.Id)), HttpStatusCode.NotFound);

        refusal.Code.ShouldBe("not_found");
    }

    [Test]
    public async Task Restore_WhenTheAssetIsUnknown_ShouldBeNotFound()
    {
        var refusal = await RefusalOfAsync(await SendAsync(TestUser.Joel, HttpMethod.Post, AssetsPath(null, Guid.NewGuid(), "restore")), HttpStatusCode.NotFound);

        refusal.Error.ShouldBe("That asset does not exist.");
    }

    [Test]
    public async Task Add_WhenTheFileNameCarriesAPath_ShouldKeepOnlyItsLastSegment()
    {
        var name = UniqueName("File path");

        var list = await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name), new FilePart("../../etc/evil.mp3", null, [1, 2])));

        list.Assets.Single(a => a.Name == name).FileName.ShouldBe("evil.mp3");
    }

    [Test]
    public async Task Add_WhenTheFileSentIsBinaryWithNoKnownExtension_ShouldKeepTheOctetStreamType()
    {
        var name = UniqueName("Unknown type");

        var list = await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name, "other"), new FilePart("data.xyz", "application/octet-stream", [1])));

        var asset = list.Assets.Single(a => a.Name == name);
        asset.ContentType.ShouldBe("application/octet-stream");
        asset.Preview.ShouldBe(DemoAssetPreview.None);
    }

    [TestCase("a.mp3", "audio/mpeg")]
    [TestCase("a.M4A", "audio/mp4")]
    [TestCase("a.aac", "audio/aac")]
    [TestCase("a.wav", "audio/wav")]
    [TestCase("a.ogg", "audio/ogg")]
    [TestCase("a.flac", "audio/flac")]
    [TestCase("a.png", "image/png")]
    [TestCase("a.jpg", "image/jpeg")]
    [TestCase("a.jpeg", "image/jpeg")]
    [TestCase("a.gif", "image/gif")]
    [TestCase("a.webp", "image/webp")]
    [TestCase("a.woff2", "font/woff2")]
    [TestCase("a.woff", "font/woff")]
    [TestCase("a.ttf", "font/ttf")]
    [TestCase("a.otf", "font/otf")]
    [TestCase("a.mp4", "video/mp4")]
    [TestCase("a.m4v", "video/mp4")]
    [TestCase("a.webm", "video/webm")]
    [TestCase("a.mov", "video/quicktime")]
    public async Task Add_WhenTheFileArrivesWithNoType_ShouldStoreTheTypeItsExtensionStandsFor(string fileName, string expected)
    {
        var name = UniqueName($"Type {fileName}");
        var list = await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name, "other"), new FilePart(fileName, null, [1, 2, 3])));

        list.Assets.Single(a => a.Name == name).ContentType.ShouldBe(expected);
    }

    [Test]
    public async Task Add_WhenADeclaredTypeDiffersFromTheExtension_ShouldKeepTheDeclaredType()
    {
        var name = UniqueName("Declared type");

        var list = await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name, "other"), new FilePart("a.mp3", "text/plain", [1])));

        list.Assets.Single(a => a.Name == name).ContentType.ShouldBe("text/plain");
    }
}
