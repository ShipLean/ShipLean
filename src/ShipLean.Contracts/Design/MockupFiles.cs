using ShipLean.Contracts.Attachments;

namespace ShipLean.Contracts.Design;

// Which files can be marked as screen mock-ups: pictures and HTML pages.
public static class MockupFiles
{
    public static bool CanMark(string name, string contentType)
        => AttachmentKinds.Of(name, contentType) == AttachmentKind.Image || AttachmentKinds.IsHtmlPage(name, contentType);
}
