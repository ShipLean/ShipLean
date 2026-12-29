using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.LocalEnvironment.Blobs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.WorkItemDetails.Attachments;

namespace ShipLean.WebApi.Tests.Schema;

// The seeded mock-up files and video: the rows' sizes, the pictures' widths and the video as the API serves it.
[TestFixture]
public class SeedDemoMediaTests : ApiFixture
{
    private sealed record SeededFile(string Name, long SizeBytes, string StorageRef);

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IBlobStore, InMemoryBlobStore>();

    private IBlobStore Blobs => Host.Services.GetRequiredService<IBlobStore>();

    [OneTimeSetUp]
    public Task PutSeedAttachmentBlobs() => SeedAttachmentBlobs.PutAllAsync(Blobs);

    private async Task<IReadOnlyList<SeededFile>> SeededFilesAsync(Guid[] ids)
    {
        await using var connection = await OpenDatabaseAsync();
        return (await connection.QueryAsync<SeededFile>(
            "SELECT name AS Name, size_bytes AS SizeBytes, storage_ref AS StorageRef FROM attachment WHERE id = ANY(@ids) ORDER BY id", new { ids })).ToList();
    }

    private async Task<byte[]> BlobAsync(string key)
    {
        var blob = await Blobs.GetAsync(key, CancellationToken.None);
        await using var content = blob!.Content;
        using var bytes = new MemoryStream();
        await content.CopyToAsync(bytes);
        return bytes.ToArray();
    }

    [Test]
    public async Task Seed_WhenLoaded_ShouldGiveEveryDemoAttachmentTheSizeOfItsBlob()
    {
        var files = await SeededFilesAsync(
            [SeedIds.Design.Page, SeedIds.Design.ScreenLight, SeedIds.Design.ScreenDark, SeedIds.Design.PageStyles, SeedIds.Attachments.Ship101Video]);

        var lengths = new List<(string Name, long Length)>();
        foreach (var file in files)
        {
            lengths.Add((file.Name, (await BlobAsync(file.StorageRef)).LongLength));
        }

        files.Count.ShouldBe(5);
        lengths.ShouldBe(files.Select(f => (f.Name, f.SizeBytes)));
    }

    [Test]
    public async Task Seed_WhenLoaded_ShouldGiveMockupPicturesOfAtLeast1000PixelsWide()
    {
        var files = await SeededFilesAsync([SeedIds.Design.ScreenLight, SeedIds.Design.ScreenDark]);

        var pictures = new List<byte[]>();
        foreach (var file in files)
        {
            pictures.Add(await BlobAsync(file.StorageRef));
        }

        pictures.Count.ShouldBe(2);
        pictures.ShouldAllBe(p => p.Take(8).SequenceEqual(PngSignature));
        // The width is the first field of the IHDR chunk, which a PNG starts with.
        pictures.Select(p => BinaryPrimitives.ReadInt32BigEndian(p.AsSpan(16))).ShouldAllBe(width => width >= 1000);
        pictures[0].SequenceEqual(pictures[1]).ShouldBeFalse();
    }

    [Test]
    public async Task Video_WhenOpened_ShouldBeServedAsPlayableMp4()
    {
        var view = await AttachmentWire.GetAsync<AttachmentVideoDto>(Api, $"api/attachments/{SeedIds.Attachments.Ship101Video}/video");
        using var response = await Api.GetAsync(view.Attachment.DownloadUrl.TrimStart('/'));
        var bytes = await response.Content.ReadAsByteArrayAsync();
        // A player seeks with ranged requests.
        using var request = new HttpRequestMessage(HttpMethod.Get, view.Attachment.DownloadUrl.TrimStart('/'));
        request.Headers.Range = new RangeHeaderValue(4, 7);
        using var part = await Client.SendAsync(request);
        var boxes = TopLevelBoxes(bytes);
        var text = Encoding.Latin1.GetString(bytes);

        view.Attachment.Kind.ShouldBe(AttachmentKind.Video);
        view.WorkItem.Id.ShouldBe(SeedIds.WorkItems.Ship101);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType.ShouldBe(new MediaTypeHeaderValue("video/mp4"));
        bytes.LongLength.ShouldBe(view.Attachment.SizeBytes);
        part.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
        (await part.Content.ReadAsStringAsync()).ShouldBe("ftyp");
        boxes[0].ShouldBe("ftyp");
        // Faststart: the index comes before the pictures, so a browser plays it while it downloads.
        boxes.IndexOf("moov").ShouldBeInRange(1, boxes.IndexOf("mdat") - 1);
        text.ShouldContain("avc1");
        text.ShouldNotContain("soun");
    }

    // The types of an MP4's top-level boxes, in file order: each box starts with its size and its type.
    private static List<string> TopLevelBoxes(byte[] bytes)
    {
        var boxes = new List<string>();
        for (var at = 0; at + 8 <= bytes.Length;)
        {
            boxes.Add(Encoding.ASCII.GetString(bytes, at + 4, 4));
            var size = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(at));
            at = size >= 8 ? at + size : bytes.Length;
        }

        return boxes;
    }
}
