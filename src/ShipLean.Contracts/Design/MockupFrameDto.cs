namespace ShipLean.Contracts.Design;

// Where a Feature's HTML mock-ups are served from: "/api/mockups/<token>/" (relative, with a trailing slash).
public sealed record MockupFrameDto(string BaseUrl);
