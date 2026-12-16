using ShipLean.Contracts.Demos;

namespace ShipLean.Contracts.Videos;

// Title, Description, Tags, Language and PlaylistId as ItemVideoText checked them. Visibility null is the channel's; CategoryId null is YouTube's default.
// Thumbnail asks for a second one-use link for a PNG or JPEG. BaseUrl is the public origin the upload links are built on.
public sealed record NewItemVideo(
    Guid WorkItemId,
    string Title,
    string Description,
    YouTubeVisibility? Visibility,
    string BaseUrl,
    string AgentStamp,
    Guid? AuthorizationId,
    IReadOnlyList<string>? Tags = null,
    string? CategoryId = null,
    string? Language = null,
    string? PlaylistId = null,
    bool Thumbnail = false);
