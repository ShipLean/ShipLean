namespace ShipLean.Contracts.Attachments;

// Which AttachmentKind a file is, from its extension or content type.
public static class AttachmentKinds
{
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg"];

    public static readonly string[] ImageTypes = ["image/png", "image/jpeg", "image/gif", "image/webp", "image/svg+xml"];

    // The stored media types that are a video. Judged by type only, never by the file name.
    public static readonly string[] VideoTypes = ["video/mp4", "video/webm", "video/quicktime"];

    // The stored media types that are a sound a browser plays. Judged by type only, never by the file name.
    public static readonly string[] AudioTypes = ["audio/mpeg", "audio/mp4", "audio/x-m4a", "audio/aac", "audio/wav", "audio/x-wav", "audio/ogg", "audio/webm", "audio/flac"];

    public static AttachmentKind Of(string name, string contentType)
    {
        var extension = Path.GetExtension(name);
        var mediaType = contentType.Split(';')[0].Trim();
        if (extension.Equals(".md", StringComparison.OrdinalIgnoreCase) || mediaType.Equals("text/markdown", StringComparison.OrdinalIgnoreCase))
        {
            return AttachmentKind.Markdown;
        }

        if (ImageExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) || ImageTypes.Contains(mediaType, StringComparer.OrdinalIgnoreCase))
        {
            return AttachmentKind.Image;
        }

        return VideoTypes.Contains(mediaType, StringComparer.OrdinalIgnoreCase) ? AttachmentKind.Video : AttachmentKind.File;
    }

    // An HTML page by its .html or .htm name or its text/html type. It opens in the mock-up sandbox, never in the app's origin.
    public static bool IsHtmlPage(string name, string contentType)
    {
        var mediaType = contentType.Split(';')[0].Trim();
        return name.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".htm", StringComparison.OrdinalIgnoreCase)
            || mediaType.Equals("text/html", StringComparison.OrdinalIgnoreCase);
    }
}
