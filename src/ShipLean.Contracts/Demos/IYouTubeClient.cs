namespace ShipLean.Contracts.Demos;

public interface IYouTubeClient
{
    string AuthorizationUrl(YouTubeClientSettings client, string redirectUri, string state);

    Task<YouTubeTokens> ExchangeCodeAsync(YouTubeClientSettings client, string code, string redirectUri, CancellationToken cancellationToken);

    Task RevokeAsync(YouTubeClientSettings client, string refreshToken, CancellationToken cancellationToken);

    Task<string> AccessTokenAsync(YouTubeClientSettings client, string refreshToken, CancellationToken cancellationToken);

    Task<YouTubeChannel> ChannelAsync(string accessToken, CancellationToken cancellationToken);

    Task<string> UploadAsync(string accessToken, YouTubeUpload upload, Stream content, long length, CancellationToken cancellationToken);

    Task<YouTubeVisibility> ReadPrivacyAsync(string accessToken, string videoId, CancellationToken cancellationToken);

    Task DeleteAsync(string accessToken, string videoId, CancellationToken cancellationToken);

    // thumbnails.set: a PNG or JPEG of at most 2 MB. YouTube refuses it (Rejected) when the channel can't use custom thumbnails yet.
    Task SetThumbnailAsync(string accessToken, string videoId, Stream image, long length, string contentType, CancellationToken cancellationToken);

    // playlistItems.insert at the end of the playlist. Rejected when the playlist doesn't exist or isn't the channel's.
    Task AddToPlaylistAsync(string accessToken, string playlistId, string videoId, CancellationToken cancellationToken);
}
