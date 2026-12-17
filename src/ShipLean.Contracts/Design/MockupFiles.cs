using ShipLean.Contracts.Attachments;

namespace ShipLean.Contracts.Design;

// Which files can be marked as screen mock-ups: pictures and HTML pages.
public static class MockupFiles
{
    public static bool CanMark(string name, string contentType)
    {
        if (AttachmentKinds.Of(name, contentType) == AttachmentKind.Image)
        {
            return true;
        }

        var mediaType = contentType.Split(';')[0].Trim();
        return name.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".htm", StringComparison.OrdinalIgnoreCase)
            || mediaType.Equals("text/html", StringComparison.OrdinalIgnoreCase);
    }
}
