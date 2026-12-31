namespace ShipLean.Contracts.Demos;

// A link to a Feature's demo page, with the video's length. PageUrl is a path (/p/...), not an absolute URL.
public sealed record FeatureDemoLinkDto(string PageUrl, string DurationLabel);
