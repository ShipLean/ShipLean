using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// GitHub issue intake, and what it still needs. The token and the webhook secret are only ever said to be set or not.
internal sealed record IssueIntakeSettingsLine(
    [property: JsonPropertyName("enabled")] bool Enabled,
    [property: JsonPropertyName("repository")] string? Repository,
    [property: JsonPropertyName("run_as")] string? RunAs,
    [property: JsonPropertyName("max_rounds")] int MaxRounds,
    [property: JsonPropertyName("has_github_repository")] bool HasGitHubRepository,
    [property: JsonPropertyName("has_agent_connection")] bool HasAgentConnection,
    [property: JsonPropertyName("github_token_set")] bool GitHubTokenSet,
    [property: JsonPropertyName("webhook_secret_set")] bool WebhookSecretSet);
