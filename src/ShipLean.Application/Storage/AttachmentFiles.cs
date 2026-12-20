using Microsoft.Net.Http.Headers;
using ShipLean.Application.Images;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Storage;

// How a file is stored, the same for a work item's attachment and a project's demo asset: the type of a file that arrives without
// one, the file name rules, the size limit while the bytes stream in, and SVG cleaning.
internal static class AttachmentFiles
{
    public const string FallbackContentType = "application/octet-stream";

    private const string BinaryOctetStream = "binary/octet-stream";

    private const string SvgContentType = "image/svg+xml";

    private const int MaxNameLength = 255;

    private const int MaxContentTypeLength = 255;

    public static string NewRef() => $"attachments/{Guid.NewGuid():N}";

    // A content type the browser would not accept becomes a download of unknown type, never an error or a header the response
    // cannot carry. Only the media type and a charset are kept, and a result over MaxContentTypeLength falls back too.
    public static string CleanContentType(string? contentType)
    {
        if (!MediaTypeHeaderValue.TryParse(contentType, out var parsed) || !parsed.MediaType.HasValue)
        {
            return FallbackContentType;
        }

        var clean = parsed.Charset.HasValue ? $"{parsed.MediaType.Value}; charset={parsed.Charset.Value}" : parsed.MediaType.Value;
        return clean.Length > MaxContentTypeLength || clean.Any(char.IsControl) ? FallbackContentType : clean;
    }

    // The type a video's extension (upper case, with its dot) stands for, or null.
    public static string? VideoTypeOf(string upperExtension) => upperExtension switch
    {
        ".MP4" or ".M4V" => "video/mp4",
        ".WEBM" => "video/webm",
        ".MOV" => "video/quicktime",
        _ => null,
    };

    // A file that arrives with no usable type (missing or octet-stream) is stored under the type its extension stands for, when typeOf knows
    // one, so a video plays with ranges. A declared type is never overridden, and the bytes are never sniffed.
    public static string StoredContentType(string? contentType, string name, Func<string, string?> typeOf)
    {
        var clean = CleanContentType(contentType);
        if (!clean.Equals(FallbackContentType, StringComparison.OrdinalIgnoreCase) && !clean.Equals(BinaryOctetStream, StringComparison.OrdinalIgnoreCase))
        {
            return clean;
        }

        return typeOf(Path.GetExtension(name).ToUpperInvariant()) ?? clean;
    }

    // The file name: its last path segment, 1 to 255 characters, with no control or direction-control characters. field names the form field a refusal belongs to.
    public static string RequireName(string? name, string? field = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw Refuse("An attachment needs a name.", field);
        }

        var trimmed = AttachmentNames.Clean(name);
        if (trimmed.Length == 0)
        {
            throw Refuse("An attachment needs a name.", field);
        }

        if (trimmed.Length > MaxNameLength)
        {
            throw Refuse($"An attachment name is at most {MaxNameLength} characters.", field);
        }

        if (trimmed.Any(char.IsControl))
        {
            throw Refuse("An attachment name cannot contain control characters.", field);
        }

        if (trimmed.Any(IsBidiControl))
        {
            throw Refuse("An attachment name cannot contain direction-control characters.", field);
        }

        return trimmed;
    }

    private static ApiException Refuse(string message, string? field)
        => field is null ? ApiException.Validation(message) : ApiException.Validation(message, field);

    // The embedding, override and isolate controls: they make a name display as something other than what is stored.
    private static bool IsBidiControl(char c) => c is >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069';

    // An SVG is read whole (it is within the file limit), cleaned, and the cleaned bytes are stored as image/svg+xml whatever
    // type was declared. Bytes that are not an SVG document are kept as they came but as an opaque download type, never an image.
    // noun and field shape the refusal for a file over maxBytes ("An asset" / "file").
    public static async Task<(long Size, string ContentType, bool Sanitized)> PutAsync(
        IBlobStore blobs, string storageRef, Stream content, string name, string contentType, long maxBytes, CancellationToken cancellationToken,
        string noun = "An attachment", string? field = null)
    {
        await using var limited = new CountingLimitStream(content, maxBytes, noun, field);
        if (!IsSvg(name, contentType))
        {
            return (await blobs.PutAsync(storageRef, limited, contentType, cancellationToken), contentType, false);
        }

        using var buffer = new MemoryStream();
        await limited.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;
        if (!SvgSanitizer.TrySanitize(buffer, out var clean))
        {
            buffer.Position = 0;
            return (await blobs.PutAsync(storageRef, buffer, FallbackContentType, cancellationToken), FallbackContentType, false);
        }

        await using var cleanStream = new MemoryStream(clean);
        return (await blobs.PutAsync(storageRef, cleanStream, SvgContentType, cancellationToken), SvgContentType, true);
    }

    private static bool IsSvg(string name, string contentType)
        => Path.GetExtension(name).Equals(".svg", StringComparison.OrdinalIgnoreCase) || contentType.StartsWith(SvgContentType, StringComparison.OrdinalIgnoreCase);
}
