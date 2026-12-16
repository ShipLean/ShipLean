using ShipLean.Contracts.Demos;

namespace ShipLean.Contracts.Videos;

// Title and Description as ItemVideoText checked them. Visibility null is the channel's. BaseUrl is the public origin the upload link is built on.
public sealed record NewItemVideo(
    Guid WorkItemId, string Title, string Description, YouTubeVisibility? Visibility, string BaseUrl, string AgentStamp, Guid? AuthorizationId);
