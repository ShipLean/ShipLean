using System.Net;
using Dapper;
using System.Net.Http.Headers;
using System.Text;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Demos.Assets;

// The file of an asset as a browser gets it: the stored type with no sniffing, ranges for sound and video, a cache that follows the file's id, and a 404 for
// anything that is not a live asset of the project in the route.
[TestFixture]
public class DemoAssetContentTests : DemoAssetWriteFixtureTests
{
    private static readonly byte[] Song = [10, 11, 12, 13, 14, 15, 16, 17, 18, 19];

    private async Task<DemoAssetDto> AddOneAsync(string name, FilePart file, string kind = "music")
        => (await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name, kind), file))).Assets.Single(a => a.Name == name);

    private Task<HttpResponseMessage> GetContentAsync(TestUser user, string url, string? range = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add(ClientHeader.Name, ApiClient.ClientId);
        request.Headers.Add(TestAuthentication.UserHeader, user.Id.ToString());
        if (range is not null)
        {
            request.Headers.Range = RangeHeaderValue.Parse(range);
        }

        return Api.Http.SendAsync(request);
    }

    [Test]
    public async Task Content_WhenAMemberAsksWithTheCurrentVersion_ShouldServeTheBytesCachedForAYear()
    {
        var asset = await AddOneAsync(UniqueName("Serve current"), new FilePart("song.mp3", "application/octet-stream", Song));

        using var response = await GetContentAsync(TestUser.Priya, asset.ContentUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe(Song);
        var cache = response.Headers.CacheControl!;
        cache.Private.ShouldBeTrue();
        cache.MaxAge.ShouldBe(TimeSpan.FromDays(365));
        cache.NoCache.ShouldBeFalse();
        cache.ToString().ShouldContain("immutable");
        response.Content.Headers.ContentType!.MediaType.ShouldBe("audio/mpeg");
    }

    [Test]
    public async Task Content_WhenTheVersionIsAnOldFileId_ShouldServeTheCurrentFileAndRevalidate()
    {
        var asset = await AddOneAsync(UniqueName("Serve old"), new FilePart("song.mp3", "audio/mpeg", Song));
        await ReadListAsync(await EditAsync(TestUser.Joel, asset.Id, Fields(asset.Name), new FilePart("new.mp3", "audio/mpeg", [1, 2, 3])));

        using var response = await GetContentAsync(TestUser.Priya, asset.ContentUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe([1, 2, 3]);
        response.Headers.CacheControl!.Private.ShouldBeTrue();
        response.Headers.CacheControl.NoCache.ShouldBeTrue();
        response.Headers.CacheControl.MaxAge.ShouldBeNull();
    }

    [Test]
    public async Task Content_WhenNoVersionIsGiven_ShouldServeTheFileAndRevalidate()
    {
        var asset = await AddOneAsync(UniqueName("Serve none"), new FilePart("song.mp3", "audio/mpeg", Song));
        var bare = asset.ContentUrl[..asset.ContentUrl.IndexOf('?', StringComparison.Ordinal)];

        using var response = await GetContentAsync(TestUser.Priya, bare);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.Private.ShouldBeTrue();
        response.Headers.CacheControl.NoCache.ShouldBeTrue();
        response.Headers.CacheControl.MaxAge.ShouldBeNull();
    }

    [Test]
    public async Task Content_WhenAnMp3WasSentAsOctetStreamAndARangeIsAsked_ShouldAnswer206WithThoseBytes()
    {
        var asset = await AddOneAsync(UniqueName("Serve range"), new FilePart("song.mp3", "application/octet-stream", Song));

        using var response = await GetContentAsync(TestUser.Priya, asset.ContentUrl, "bytes=3-6");

        response.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe([13, 14, 15, 16]);
        response.Content.Headers.ContentRange!.ToString().ShouldBe("bytes 3-6/10");
        response.Content.Headers.ContentType!.MediaType.ShouldBe("audio/mpeg");
    }

    [Test]
    public async Task Content_WhenAnOpenEndedRangeIsAsked_ShouldAnswerTheRestOfTheFile()
    {
        var asset = await AddOneAsync(UniqueName("Serve open range"), new FilePart("song.mp3", "audio/mpeg", Song));

        using var response = await GetContentAsync(TestUser.Priya, asset.ContentUrl, "bytes=7-");

        response.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe([17, 18, 19]);
    }

    [Test]
    public async Task Content_WhenAClipIsAskedForARange_ShouldAnswer206()
    {
        var asset = await AddOneAsync(UniqueName("Serve clip"), new FilePart("clip.mp4", null, Song), "clip");

        using var response = await GetContentAsync(TestUser.Priya, asset.ContentUrl, "bytes=0-1");

        response.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("video/mp4");
    }

    [Test]
    public async Task Content_WhenAPngWasSentAsOctetStream_ShouldServeItAsAPngInPlace()
    {
        var asset = await AddOneAsync(UniqueName("Serve png"), new FilePart("logo.png", "application/octet-stream", [1, 2, 3]), "logo");

        using var response = await GetContentAsync(TestUser.Priya, asset.ContentUrl);

        response.Content.Headers.ContentType!.MediaType.ShouldBe("image/png");
        response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("inline");
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
    }

    [Test]
    public async Task Content_WhenAWoff2WasSentAsOctetStream_ShouldServeItAsAFontDownload()
    {
        var asset = await AddOneAsync(UniqueName("Serve font"), new FilePart("face.woff2", "application/octet-stream", [1, 2, 3]), "font");

        using var response = await GetContentAsync(TestUser.Priya, asset.ContentUrl);

        response.Content.Headers.ContentType!.MediaType.ShouldBe("font/woff2");
        response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
        response.Content.Headers.ContentDisposition.FileName.ShouldBe("face.woff2");
    }

    [Test]
    public async Task Content_WhenAnSvgHasAScript_ShouldServeItCleanedAndSandboxed()
    {
        var svg = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 10 10\" onload=\"alert(1)\"><script>alert(2)</script><circle cx=\"5\" cy=\"5\" r=\"4\"/></svg>");
        var asset = await AddOneAsync(UniqueName("Serve svg"), new FilePart("mark.svg", "image/svg+xml", svg), "logo");

        using var response = await GetContentAsync(TestUser.Priya, asset.ContentUrl);

        var body = await response.Content.ReadAsStringAsync();
        body.ShouldContain("circle");
        body.ShouldNotContain("script");
        body.ShouldNotContain("onload");
        response.Content.Headers.ContentType!.MediaType.ShouldBe("image/svg+xml");
        response.Headers.GetValues("Content-Security-Policy").Single().ShouldStartWith("sandbox; default-src 'none'");
    }

    [Test]
    public async Task Content_WhenTheAssetWasRemoved_ShouldBeNotFound()
    {
        var asset = await AddOneAsync(UniqueName("Serve removed"), new FilePart("song.mp3", "audio/mpeg", Song));
        using (var before = await GetContentAsync(TestUser.Priya, asset.ContentUrl))
        {
            before.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        await ReadListAsync(await SendAsync(TestUser.Joel, HttpMethod.Delete, AssetsPath(null, asset.Id)));

        using var response = await GetContentAsync(TestUser.Priya, asset.ContentUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Content_WhenTheAssetIsUnknown_ShouldBeNotFound()
    {
        using var response = await GetContentAsync(TestUser.Priya, AssetsPath(null, Guid.NewGuid(), "content"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Content_WhenTheBytesAreGone_ShouldBeNotFoundBeforeAnyHeaderIsWritten()
    {
        var fileName = $"gone-{Guid.NewGuid():N}.mp4";
        var asset = await AddOneAsync(UniqueName("Serve gone"), new FilePart(fileName, "video/mp4", Song), "clip");
        using (var before = await GetContentAsync(TestUser.Priya, asset.ContentUrl))
        {
            before.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        await using (var connection = await OpenDatabaseAsync())
        {
            var storageRef = await connection.QuerySingleAsync<string>("SELECT storage_ref FROM attachment WHERE name = @fileName", new { fileName });
            await Memory.DeleteAsync(storageRef, CancellationToken.None);
        }

        using var response = await GetContentAsync(TestUser.Priya, asset.ContentUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task EveryRoute_WhenTheAssetBelongsToAnotherProject_ShouldBeNotFound()
    {
        var statuses = new List<(string Route, HttpStatusCode Status)>();
        await using (var connection = await OpenDatabaseAsync())
        {
            var (theirs, _) = await new DemoAssetBuilder(SeedIds.Projects.Pay).WithName(UniqueName("Theirs")).InsertAsync(connection, Memory);
            var (removed, _) = await new DemoAssetBuilder(SeedIds.Projects.Pay).WithName(UniqueName("Theirs removed")).Removed().InsertAsync(connection, Memory);
            var routes = new (HttpMethod Method, Guid Asset, string? Tail)[]
            {
                (HttpMethod.Get, theirs, "content"),
                (HttpMethod.Delete, theirs, null),
                (HttpMethod.Post, removed, "restore"),
            };
            foreach (var (method, asset, tail) in routes)
            {
                using var response = await SendAsync(TestUser.Joel, method, AssetsPath(Project, asset, tail));
                statuses.Add(($"{method} {tail}", response.StatusCode));
            }

            using var edit = await EditAsync(TestUser.Joel, theirs, Fields(UniqueName("Hijack")), null);
            statuses.Add(("PUT", edit.StatusCode));
        }

        statuses.Where(s => s.Status != HttpStatusCode.NotFound).ShouldBeEmpty();
        statuses.Count.ShouldBe(4);
    }

    [Test]
    public async Task EveryRoute_WhenTheAssetBelongsToAnotherProject_ShouldLeaveItAsItWas()
    {
        Guid theirs;
        await using (var connection = await OpenDatabaseAsync())
        {
            (theirs, _) = await new DemoAssetBuilder(SeedIds.Projects.Pay).WithName(UniqueName("Theirs kept")).InsertAsync(connection, Memory);
        }

        using var removal = await SendAsync(TestUser.Joel, HttpMethod.Delete, AssetsPath(Project, theirs));

        removal.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ListAsync(SeedIds.Projects.Pay)).Assets.Any(a => a.Id == theirs).ShouldBeTrue();
    }
}
