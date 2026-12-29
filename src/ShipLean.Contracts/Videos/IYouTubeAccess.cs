namespace ShipLean.Contracts.Videos;

// The way in to a project's YouTube channel for calls about its videos. The caller checks access to the project first.
public interface IYouTubeAccess
{
    // An access token for the project's connected channel. Never log it.
    Task<string> OpenAsync(Guid projectId, CancellationToken cancellationToken = default);
}
