namespace ShipLean.Contracts.Design;

// Where a work item's HTML pages are served from: "/api/mockups/<token>/" (relative, with a trailing slash).
public sealed record MockupFrameDto(string BaseUrl)
{
    public static MockupFrameDto For(string token) => new($"/api/mockups/{token}/");
}
