using ShipLean.Application.Fakes.YouTube;
using ShipLean.Contracts.Demos;

namespace ShipLean.WebApi.Tests.Demos;

// The fake client with calls that can be made to fail on their own, which the fake cannot do (its failures stop every call). Nothing else changes.
internal sealed class FaultingYouTubeClient : IYouTubeClient
{
    public FakeYouTubeClient Inner { get; } = new();

    // Thrown by ReadPrivacyAsync when set.
    public Exception? ReadBackThrows { get; set; }

    // Runs before ReadPrivacyAsync when set, so a test can stop the host while a sent video is checked.
    public Action? BeforeReadBack { get; set; }

    // Thrown by DeleteAsync when set; the video then stays in the fake.
    public Exception? DeleteThrows { get; set; }

    // Thrown by SetPrivacyAsync when set; the video's visibility then stays as it was.
    public Exception? SetPrivacyThrows { get; set; }

    // Runs before SetThumbnailAsync when set; what it throws, SetThumbnailAsync throws, and the video then keeps the thumbnail it had.
    public Action? BeforeThumbnail { get; set; }

    // Awaited inside SetThumbnailAsync when set, so a test can act while a thumbnail is on its way.
    public Func<Task>? DuringThumbnail { get; set; }

    public string AuthorizationUrl(YouTubeClientSettings client, string redirectUri, string state) => Inner.AuthorizationUrl(client, redirectUri, state);

    public Task<YouTubeTokens> ExchangeCodeAsync(YouTubeClientSettings client, string code, string redirectUri, CancellationToken cancellationToken)
        => Inner.ExchangeCodeAsync(client, code, redirectUri, cancellationToken);

    public Task RevokeAsync(YouTubeClientSettings client, string refreshToken, CancellationToken cancellationToken) => Inner.RevokeAsync(client, refreshToken, cancellationToken);

    public Task<string> AccessTokenAsync(YouTubeClientSettings client, string refreshToken, CancellationToken cancellationToken) => Inner.AccessTokenAsync(client, refreshToken, cancellationToken);

    public Task<YouTubeChannel> ChannelAsync(string accessToken, CancellationToken cancellationToken) => Inner.ChannelAsync(accessToken, cancellationToken);

    public Task<string> UploadAsync(string accessToken, YouTubeUpload upload, Stream content, long length, CancellationToken cancellationToken)
        => Inner.UploadAsync(accessToken, upload, content, length, cancellationToken);

    public async Task<YouTubeVisibility> ReadPrivacyAsync(string accessToken, string videoId, CancellationToken cancellationToken)
    {
        BeforeReadBack?.Invoke();
        cancellationToken.ThrowIfCancellationRequested();
        return ReadBackThrows is { } failure ? throw failure : await Inner.ReadPrivacyAsync(accessToken, videoId, cancellationToken);
    }

    public Task DeleteAsync(string accessToken, string videoId, CancellationToken cancellationToken)
        => DeleteThrows is { } failure ? Task.FromException(failure) : Inner.DeleteAsync(accessToken, videoId, cancellationToken);

    public Task<YouTubeVisibility> SetPrivacyAsync(string accessToken, string videoId, YouTubeVisibility visibility, CancellationToken cancellationToken)
        => SetPrivacyThrows is { } failure
            ? Task.FromException<YouTubeVisibility>(failure)
            : Inner.SetPrivacyAsync(accessToken, videoId, visibility, cancellationToken);

    public async Task SetThumbnailAsync(string accessToken, string videoId, Stream image, long length, string contentType, CancellationToken cancellationToken)
    {
        BeforeThumbnail?.Invoke();
        cancellationToken.ThrowIfCancellationRequested();
        if (DuringThumbnail is { } during)
        {
            await during();
        }

        await Inner.SetThumbnailAsync(accessToken, videoId, image, length, contentType, cancellationToken);
    }

    public Task AddToPlaylistAsync(string accessToken, string playlistId, string videoId, CancellationToken cancellationToken)
        => Inner.AddToPlaylistAsync(accessToken, playlistId, videoId, cancellationToken);
}
