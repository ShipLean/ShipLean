using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Identity;
using Dapper;

namespace ShipLean.WebApi.Tests.Demos.Assets;

// What the Demos settings answer holds for a project's assets, read from the database. Each test uses a project of its own, so the lists don't mix.
// Labels are literals: the viewer is Joel, who reads in Asia/Bangkok (UTC+7), and Priya, who has no zone and reads in UTC.
[TestFixture]
public class DemoAssetsReadTests : ApiFixture
{
    private static readonly DateTimeOffset Morning = new(2024, 3, 10, 3, 0, 0, TimeSpan.Zero);

    [OneTimeSetUp]
    public Task SetZoneAsync() => ViewerZoneArrange.SetAsync(Api, TestUser.Joel, ViewerZoneTestData.BangkokId);

    private async Task<(Guid AssetId, Guid AttachmentId)> InsertAsync(DemoAssetBuilder builder)
    {
        await using var connection = await OpenDatabaseAsync();
        return await builder.InsertAsync(connection, Host.Services.GetRequiredService<IBlobStore>());
    }

    private async Task<DemoAssetsDto> ListAsync(Guid projectId)
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IDemoAssets>().ListAsync(projectId);
    }

    // The projects are shared by the tests of this class, so each test names its assets with a prefix of its own and reads only those.
    private async Task<IReadOnlyList<DemoAssetDto>> ListAsync(Guid projectId, string prefix)
        => [.. (await ListAsync(projectId)).Assets.Where(a => a.Name.StartsWith(prefix, StringComparison.Ordinal))];

    private async Task<IReadOnlyList<DemoAssetFile>> FilesAsync(Guid projectId, string prefix, DemoAssetKind? kind = null)
    {
        using var scope = Host.Services.CreateScope();
        return [.. (await scope.ServiceProvider.GetRequiredService<IDemoAssets>().FilesAsync(projectId, kind)).Where(f => f.Name.StartsWith(prefix, StringComparison.Ordinal))];
    }

    private static DemoAssetBuilder Asset(Guid project, string name) => new DemoAssetBuilder(project).WithName(name).AddedAt(Morning);

    [Test]
    public async Task List_WhenKindsAndNamesMix_ShouldOrderByKindThenName()
    {
        var project = SeedIds.Projects.Pay;
        await InsertAsync(Asset(project, "o-zeta").OfKind(DemoAssetKind.Image));
        await InsertAsync(Asset(project, "o-Beta").OfKind(DemoAssetKind.Music));
        await InsertAsync(Asset(project, "o-Voice one").OfKind(DemoAssetKind.Voice));
        await InsertAsync(Asset(project, "o-alpha").OfKind(DemoAssetKind.Music));
        await InsertAsync(Asset(project, "o-Misc").OfKind(DemoAssetKind.Other));

        var list = await ListAsync(project);

        list.Assets.Where(a => a.Name.StartsWith("o-", StringComparison.Ordinal)).Select(a => a.Name).ShouldBe(["o-alpha", "o-Beta", "o-Voice one", "o-zeta", "o-Misc"]);
        list.MaxBytes.ShouldBe(25L * 1024 * 1024);
    }

    [Test]
    public async Task List_WhenAssetIsRemoved_ShouldLeaveItOut()
    {
        var project = SeedIds.Projects.Mob;
        await InsertAsync(Asset(project, "r-Kept"));
        var (removedId, _) = await InsertAsync(Asset(project, "r-Gone").Removed());

        var before = await ListAsync(project, "r-");
        var filesBefore = await FilesAsync(project, "r-");
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync("UPDATE demo_asset SET archived_at = NULL WHERE id = @removedId", new { removedId });
        }

        var after = await ListAsync(project, "r-");

        before.Select(a => a.Name).ShouldBe(["r-Kept"]);
        filesBefore.Select(f => f.Name).ShouldBe(["r-Kept"]);
        after.Select(a => a.Name).ShouldBe(["r-Gone", "r-Kept"]);
    }

    [Test]
    public async Task List_WhenAssetBelongsToAnotherProject_ShouldNotShowIt()
    {
        await InsertAsync(Asset(SeedIds.Projects.Ops, "x-Theirs"));
        await InsertAsync(Asset(SeedIds.Projects.Data, "x-Ours"));

        var ours = await ListAsync(SeedIds.Projects.Data, "x-");
        var theirs = await ListAsync(SeedIds.Projects.Ops, "x-");

        ours.Select(a => a.Name).ShouldBe(["x-Ours"]);
        theirs.Select(a => a.Name).ShouldBe(["x-Theirs"]);
    }

    [Test]
    public async Task List_WhenAFileIsGiven_ShouldCarryItsFieldsAndAVersionedUrl()
    {
        var project = SeedIds.Projects.Part;
        var (assetId, attachmentId) = await InsertAsync(
            Asset(project, "f-Explainer bed").OfKind(DemoAssetKind.Music).WithNote("Calm.").WithSource("x-Ours").WithFile("bed.mp3", "audio/mpeg", [1, 2, 3, 4]));

        var asset = (await ListAsync(project, "f-")).Single();

        asset.ShouldBe(new DemoAssetDto(
            assetId, "f-Explainer bed", DemoAssetKind.Music, "Calm.", "x-Ours", "bed.mp3", "audio/mpeg", 4, "added Sun 10 Mar 2024 by Priya Shah", DemoAssetPreview.Audio,
            $"/api/projects/{project}/demo-assets/{assetId}/content?v={attachmentId:N}"));
    }

    [Test]
    public async Task List_WhenNoAgentSentTheFile_ShouldNameTheAdderOnly()
    {
        var project = SeedIds.Projects.Data;
        await InsertAsync(Asset(project, "l-By hand").AddedBy(SeedIds.Users.Priya));

        var label = (await ListAsync(project, "l-")).Single().AddedLabel;

        label.ShouldBe("added Sun 10 Mar 2024 by Priya Shah");
    }

    [Test]
    public async Task List_WhenAnAgentSentTheFile_ShouldNameTheAgentForTheAdder()
    {
        var project = SeedIds.Projects.Ops;
        await InsertAsync(Asset(project, "l-By agent").SentByAgent("Claude Code"));

        var label = (await ListAsync(project, "l-")).Single().AddedLabel;

        label.ShouldBe("added Sun 10 Mar 2024 by Claude Code for Priya Shah");
    }

    [Test]
    public async Task Preview_WhenTypesVary_ShouldComeFromTheStoredType()
    {
        var project = SeedIds.Projects.Pay;
        var types = new (string Name, string FileName, string ContentType)[]
        {
            ("p-mp3", "a.mp3", "audio/mpeg"),
            ("p-flac", "a.flac", "audio/flac"),
            ("p-mp4", "a.mp4", "video/mp4"),
            ("p-png", "a.png", "image/png"),
            ("p-bin", "a.bin", "application/octet-stream"),
            ("p-woff", "a.woff2", "font/woff2"),
            ("p-lying-name", "looks-like.png", "text/html"),
            ("p-lying-name-audio", "looks-like.mp3", "application/octet-stream"),
        };
        foreach (var (name, fileName, contentType) in types)
        {
            await InsertAsync(Asset(project, name).WithFile(fileName, contentType, [1]));
        }

        var previews = (await ListAsync(project, "p-")).OrderBy(a => a.Name, StringComparer.Ordinal).Select(a => (a.Name, a.Preview)).ToList();

        previews.ShouldBe(
            [
                ("p-bin", DemoAssetPreview.None),
                ("p-flac", DemoAssetPreview.Audio),
                ("p-lying-name", DemoAssetPreview.None),
                ("p-lying-name-audio", DemoAssetPreview.None),
                ("p-mp3", DemoAssetPreview.Audio),
                ("p-mp4", DemoAssetPreview.Video),
                ("p-png", DemoAssetPreview.Image),
                ("p-woff", DemoAssetPreview.None),
            ]);
    }

    [Test]
    public async Task Preview_WhenAnSvgWasNotCleaned_ShouldBeNoneAndWhenCleanedImage()
    {
        var project = SeedIds.Projects.Mob;
        await InsertAsync(Asset(project, "svg-clean").WithFile("a.svg", "image/svg+xml", [1]).Sanitized());
        await InsertAsync(Asset(project, "svg-raw").WithFile("b.svg", "image/svg+xml", [1]));

        var previews = (await ListAsync(project, "svg-")).OrderBy(a => a.Name, StringComparer.Ordinal).Select(a => (a.Name, a.Preview)).ToList();

        previews.ShouldBe([("svg-clean", DemoAssetPreview.Image), ("svg-raw", DemoAssetPreview.None)]);
    }

    [Test]
    public async Task Files_WhenAKindIsGiven_ShouldHoldOnlyThatKind()
    {
        var project = SeedIds.Projects.Part;
        await InsertAsync(Asset(project, "k-music").OfKind(DemoAssetKind.Music));
        await InsertAsync(Asset(project, "k-voice").OfKind(DemoAssetKind.Voice).WithFile("v.safetensors", "application/octet-stream", [1, 2]));

        var voices = await FilesAsync(project, "k-", DemoAssetKind.Voice);
        var all = await FilesAsync(project, "k-");

        voices.Select(f => (f.Name, f.FileName, f.SizeBytes)).ShouldBe([("k-voice", "v.safetensors", 2L)]);
        all.Select(f => f.Name).ShouldBe(["k-music", "k-voice"]);
    }

    [Test]
    public async Task GetSettings_WhenViewedFromTwoZones_ShouldDateTheLabelInEach()
    {
        var project = SeedIds.Projects.Ship;
        await InsertAsync(new DemoAssetBuilder(project).WithName("Zone check").AddedAt(new DateTimeOffset(2024, 3, 10, 20, 0, 0, TimeSpan.Zero)));

        var inBangkok = await LabelAsync(TestUser.Joel, project);
        var inUtc = await LabelAsync(TestUser.Priya, project);

        inBangkok.ShouldBe("added Mon 11 Mar 2024 by Priya Shah");
        inUtc.ShouldBe("added Sun 10 Mar 2024 by Priya Shah");
    }

    private async Task<string> LabelAsync(TestUser user, Guid project)
    {
        using var response = await Api.ActingAs(user).GetAsync($"api/projects/{project}/demo-settings");
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK, text);
        return JsonNode.Parse(text)!["assets"]!["assets"]![0]!["addedLabel"]!.GetValue<string>();
    }
}
