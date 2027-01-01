using ShipLean.Contracts.Demos;

namespace ShipLean.Application.Features.Demos.Runs;

// What the winner of a run gets. BaseUrl has no trailing slash.
public sealed record DemoRunGrant(
    string ItemKey, string BaseUrl, string UploadUrl, DateTimeOffset ExpiresAt, long MaxVideoBytes, DemoBrand Brand, DemoPromptAssets? Assets);
