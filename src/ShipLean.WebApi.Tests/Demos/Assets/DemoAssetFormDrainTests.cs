using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.Demos.Assets;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Errors;

namespace ShipLean.WebApi.Tests.Demos.Assets;

// A form that is refused is still read to the end, up to the file limit, so the browser gets the message and not a dropped connection. The form is given
// straight to the service, over a body that counts what was read from it.
[TestFixture]
public class DemoAssetFormDrainTests : DemoAssetWriteFixtureTests
{
    private const int FileLimit = 1024 * 1024;

    private const string Boundary = "drainboundary";

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.AddSingleton(new AttachmentLimits(FileLimit));
    };

    // An empty name, a kind, then a file part of the given size.
    private static byte[] FormWithEmptyName(int fileBytes)
    {
        var head = $"--{Boundary}\r\nContent-Disposition: form-data; name=\"name\"\r\n\r\n\r\n"
            + $"--{Boundary}\r\nContent-Disposition: form-data; name=\"kind\"\r\n\r\nmusic\r\n"
            + $"--{Boundary}\r\nContent-Disposition: form-data; name=\"file\"; filename=\"a.mp3\"\r\nContent-Type: audio/mpeg\r\n\r\n";
        var tail = $"\r\n--{Boundary}--\r\n";
        return [.. Encoding.ASCII.GetBytes(head), .. new byte[fileBytes], .. Encoding.ASCII.GetBytes(tail)];
    }

    private async Task<(ApiException Refusal, long Read, long Total)> RefuseAsync(int fileBytes)
    {
        var bytes = FormWithEmptyName(fileBytes);
        var body = new CountingStream(bytes);
        var context = new DefaultHttpContext();
        context.Request.ContentType = $"multipart/form-data; boundary={Boundary}";
        context.Request.Body = body;
        await using var scope = Host.Services.CreateAsyncScope();
        var forms = scope.ServiceProvider.GetRequiredService<IDemoAssetForms>();

        var refusal = await Should.ThrowAsync<ApiException>(() => forms.AddAsync(Project, context.Request));

        return (refusal, body.BytesRead, bytes.Length);
    }

    [Test]
    public async Task Add_WhenTheNameIsRefused_ShouldReadTheWholeBody()
    {
        var (refusal, read, total) = await RefuseAsync(300 * 1024);

        refusal.Field.ShouldBe("name");
        read.ShouldBe(total);
    }

    [Test]
    public async Task Add_WhenTheNameIsRefusedAndTheBodyIsFarOverTheLimit_ShouldStopSoonAfterTheLimit()
    {
        var (refusal, read, total) = await RefuseAsync(3 * FileLimit);

        refusal.Field.ShouldBe("name");
        read.ShouldBeGreaterThan(FileLimit);
        read.ShouldBeLessThan(FileLimit + 64 * 1024);
        read.ShouldBeLessThan(total);
    }

    private sealed class CountingStream(byte[] bytes) : ForwardOnlyStream
    {
        private readonly MemoryStream _inner = new(bytes);

        public long BytesRead { get; private set; }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await _inner.ReadAsync(buffer, cancellationToken);
            BytesRead += read;
            return read;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }
}
