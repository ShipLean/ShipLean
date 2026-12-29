using Npgsql;
using ShipLean.Application.Integrations;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Videos;

namespace ShipLean.Application.Features.Demos.YouTube;

// Opens the channel as YouTubeSend does for an upload, with each way it can't be opened as an error a person can act on.
public sealed class YouTubeAccess(NpgsqlDataSource dataSource, IYouTubeSettings settings, IYouTubeClient client, IntegrationTokens tokens) : IYouTubeAccess
{
    public async Task<string> OpenAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var app = await settings.GetAsync(cancellationToken) ?? throw ApiException.NotFound("YouTube isn't set up on this instance.");
        var channel = await YouTubeSend.ChannelAsync(dataSource, projectId, cancellationToken)
            ?? throw ApiException.Conflict("The project has no connected YouTube channel. Connect one in Project settings.");
        try
        {
            return await client.AccessTokenAsync(app, tokens.Unprotect(channel.RefreshToken), cancellationToken);
        }
        catch (YouTubeFailureException failure)
        {
            throw ApiException.Conflict(failure.Message);
        }
    }
}
