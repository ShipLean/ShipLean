using System.Text.Json;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.Instance.AgentConnections;

// An agent_connection row without its callback token hash; Dapper maps the columns onto the constructor by name.
internal sealed record AgentConnectionRow(
    Guid Id, string Type, string Name, string ReceiverUrl, string SigningSecretProtected, string SigningSecretLast4, string CallbackTokenLast4,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, DateTimeOffset? ArchivedAt, string? CursorJson, string? ApiKeyProtected, string? ApiKeyLast4)
{
    public const string Columns =
        "id, type, name, receiver_url AS receiverUrl, signing_secret_protected AS signingSecretProtected, signing_secret_last4 AS signingSecretLast4, "
        + "callback_token_last4 AS callbackTokenLast4, created_at AS createdAt, updated_at AS updatedAt, archived_at AS archivedAt, "
        + "cursor::text AS cursorJson, api_key_protected AS apiKeyProtected, api_key_last4 AS apiKeyLast4";

    public CursorConnectionSettings? CursorSettings => CursorJson is null ? null : JsonSerializer.Deserialize<CursorConnectionSettings>(CursorJson, JsonSerializerOptions.Web);

    public AgentConnectionDto ToDto() => new(Id, Type, Name, ReceiverUrl, SigningSecretLast4, CallbackTokenLast4, CreatedAt, UpdatedAt, ArchivedAt, CursorSettings, ApiKeyLast4);
}
