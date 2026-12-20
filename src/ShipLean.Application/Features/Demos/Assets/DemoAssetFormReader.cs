using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using ShipLean.Application.Storage;
using ShipLean.Application.Uploads;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Demos.Assets;

// Reads the page's multipart form in order: the text parts name, kind, whenToUse and source, then the file part, which is left unread for the store to stream.
// A text part is at most 4 KB; a longer one is refused as its own field is.
internal sealed class DemoAssetFormReader
{
    private const int MaxTextBytes = 4 * 1024;

    // A kind that is not one of the seven: the writes refuse it in its turn with the kind's message.
    internal const DemoAssetKind UnknownKind = (DemoAssetKind)(-1);

    private static readonly IReadOnlyDictionary<string, string> TooLong = new Dictionary<string, string>
    {
        ["name"] = "Give the asset a name of 1 to 120 characters.",
        ["kind"] = "Pick a kind: music, voice, logo, image, font, clip or other.",
        ["whenToUse"] = "When to use it can be at most 500 characters.",
        ["source"] = "Source and licence can be at most 300 characters.",
    };

    private readonly Dictionary<string, string> _text = [];

    private DemoAssetFormReader()
    {
    }

    // The part that holds the file, or null when the form has none (a part with no file name is the browser's empty file input).
    public MultipartSection? File { get; private set; }

    public DemoAssetFields Fields => new(
        _text.GetValueOrDefault("name") ?? string.Empty,
        KindOf(_text.GetValueOrDefault("kind")),
        _text.GetValueOrDefault("whenToUse"),
        _text.GetValueOrDefault("source"));

    public string FileName => File is { } section ? FileNameOf(section) : string.Empty;

    // A request that is not multipart reads as an empty form.
    public static async Task<DemoAssetFormReader> ReadAsync(HttpRequest request, long maxFileBytes, CancellationToken cancellationToken)
    {
        var form = new DemoAssetFormReader();
        if (MultipartUpload.BoundaryOf(request) is not { } boundary)
        {
            return form;
        }

        MultipartUpload.CapBody(request, maxFileBytes);
        var reader = new MultipartReader(boundary, request.Body);
        try
        {
            while (await reader.ReadNextSectionAsync(cancellationToken) is { } section)
            {
                if (MultipartUpload.IsFilePart(section))
                {
                    form.File = FileNameOf(section).Length == 0 ? null : section;
                    break;
                }

                await form.ReadTextAsync(section, cancellationToken);
            }
        }
        catch (InvalidDataException)
        {
            throw MultipartUpload.Unreadable();
        }
        catch (IOException error) when (MultipartUpload.IsTruncation(error))
        {
            throw MultipartUpload.Unreadable();
        }

        return form;
    }

    // Reads what is left of a refused form, up to the limit, so the browser gets the message and not a dropped connection.
    public static async Task DrainAsync(HttpRequest request, long maxFileBytes, CancellationToken cancellationToken)
    {
        var chunk = new byte[16 * 1024];
        long total = 0;
        try
        {
            int read;
            while (total <= maxFileBytes && (read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
            {
                total += read;
            }
        }
        catch (IOException)
        {
            // The sender went away, or the body is over the server's cap: the answer is the refusal either way.
        }
    }

    private async Task ReadTextAsync(MultipartSection section, CancellationToken cancellationToken)
    {
        if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition)
            || HeaderUtilities.RemoveQuotes(disposition.Name).Value is not { } name
            || !TooLong.TryGetValue(name, out var tooLong))
        {
            return;
        }

        var bytes = await MultipartUpload.ReadAllAsync(section.Body, MaxTextBytes, ApiException.Validation(tooLong, name), cancellationToken);
        _text[name] = Encoding.UTF8.GetString(bytes);
    }

    private static DemoAssetKind KindOf(string? text)
        => text is { Length: > 0 } && text.All(char.IsLetter) && Enum.TryParse<DemoAssetKind>(text, ignoreCase: true, out var kind) ? kind : UnknownKind;

    private static string FileNameOf(MultipartSection section)
    {
        var disposition = ContentDispositionHeaderValue.Parse(section.ContentDisposition);
        return (disposition.FileNameStar.HasValue ? disposition.FileNameStar.Value : HeaderUtilities.RemoveQuotes(disposition.FileName).Value) ?? string.Empty;
    }

    // The file part as the store reads it: a body that ends early is a validation error, not a failure of the server.
    public DemoAssetUpload? Upload() => File is { } section ? new DemoAssetUpload(FileName, section.ContentType, new UnreadableUploadStream(section.Body)) : null;
}
