using System.Text.RegularExpressions;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Instance.AgentConnections;

// What a cursor-cloud connection must satisfy before it is saved: the settings (origins, pool, model, cap) and the shape of the key.
// Whether Cursor accepts the key is a separate check, made against Cursor itself (AgentConnectionAdmin).
public static partial class CursorConnectionRules
{
    public const int MinKeyLength = 8;
    public const int MaxKeyLength = 500;
    public const int MaxPoolLength = 100;
    public const int MaxModelLength = 100;
    private const int MaxUrl = 2000;

    // The settings as they are stored: trimmed, an empty pool, model or agent origin as null, and both origins checked.
    public static CursorConnectionSettings Settings(CursorConnectionSettings? settings)
    {
        var cursor = settings ?? new CursorConnectionSettings();
        if (cursor.Auth is not (CursorAuthModes.ServiceAccount or CursorAuthModes.SharedKey))
        {
            throw ApiException.Validation("Auth must be serviceAccount or sharedKey.", "cursor.auth");
        }
        if (cursor.MaxLiveSessionsPerProject is < CursorConnectionSettings.MinLiveSessionsPerProject or > CursorConnectionSettings.MaxLiveSessionsPerProjectLimit)
        {
            throw ApiException.Validation("Max live sessions per project must be from 1 to 50.", "cursor.maxLiveSessionsPerProject");
        }
        var agentOrigin = Blank(cursor.AgentOrigin);
        return cursor with
        {
            ApiOrigin = Origin(cursor.ApiOrigin, "cursor.apiOrigin", "The Cursor API origin"),
            AgentOrigin = agentOrigin is null ? null : Origin(agentOrigin, "cursor.agentOrigin", "The agent origin"),
            Pool = Pool(cursor.Pool),
            DefaultModel = Model(cursor.DefaultModel),
        };
    }

    // The key, trimmed. Required on create; on an edit null (or blank) keeps the saved key and comes back null.
    public static string? Key(string? value, bool required)
    {
        var key = Blank(value);
        if (key is null)
        {
            return required ? throw ApiException.Validation("A Cursor connection needs an API key.", "apiKey") : null;
        }
        return key.Length is < MinKeyLength or > MaxKeyLength || key.Any(c => char.IsControl(c) || char.IsWhiteSpace(c))
            ? throw ApiException.Validation($"A Cursor API key is {MinKeyLength} to {MaxKeyLength} characters with no spaces.", "apiKey")
            : key;
    }

    // https, or http on localhost; no credentials or fragment.
    private static string Origin(string? value, string field, string label)
    {
        var text = value?.Trim() ?? string.Empty;
        var ok = text.Length <= MaxUrl
            && Uri.TryCreate(text, UriKind.Absolute, out var uri)
            && uri.UserInfo.Length == 0
            && uri.Fragment.Length == 0
            && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback));
        return ok ? text : throw ApiException.Validation($"{label} must be an https address, or an http address on localhost, with no credentials.", field);
    }

    private static string? Pool(string? value)
    {
        var pool = Blank(value);
        return pool is null || PoolName().IsMatch(pool)
            ? pool
            : throw ApiException.Validation($"A pool name starts with a letter or digit and has at most {MaxPoolLength} letters, digits, spaces, dots, dashes and underscores.", "cursor.pool");
    }

    private static string? Model(string? value)
    {
        var model = Blank(value);
        return model is null || (model.Length <= MaxModelLength && !model.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
            ? model
            : throw ApiException.Validation($"A model id has at most {MaxModelLength} characters and no spaces.", "cursor.defaultModel");
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._ -]{0,99}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex PoolName();
}
