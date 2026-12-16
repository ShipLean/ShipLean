namespace ShipLean.Contracts.Demos;

// Tags, CategoryId (YouTube's numeric id, such as "28") and Language (a BCP-47 code, for both the text and the audio) are optional; null sends none.
public sealed record YouTubeUpload(
    string Title, string Description, YouTubeVisibility Visibility, string ContentType, IReadOnlyList<string>? Tags = null, string? CategoryId = null, string? Language = null);
