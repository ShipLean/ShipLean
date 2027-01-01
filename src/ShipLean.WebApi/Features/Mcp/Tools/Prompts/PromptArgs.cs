using System.Globalization;
using System.Text.Json;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;

namespace ShipLean.WebApi.Features.Mcp.Tools.Prompts;

// The arguments the prompt tools share: `prompt` (a camelCase prompt key) and `version` / `based_on` (a version number or built-in).
internal static class PromptArgs
{
    public const string BuiltIn = "built-in";

    public static string ValidKeys { get; } = string.Join(", ", Enum.GetValues<PromptKey>().Select(PromptKeys.ToWire));

    public static PromptKey Key(string? prompt)
        => PromptKeys.TryParse(prompt?.Trim(), out var key)
            ? key
            : throw ApiException.Validation($"There is no prompt \"{prompt}\". Use one of: {ValidKeys}.", "prompt");

    // A version number (1 or more), or null for built-in. Accepts a JSON number, the string built-in, or a string holding a number, with or without the
    // v the tools write it with (v3).
    public static int? Version(JsonElement? value, string field)
    {
        var invalid = ApiException.Validation($"{field} must be a version number such as 3, or {BuiltIn}.", field);
        switch (value)
        {
            case { ValueKind: JsonValueKind.Number } number:
                return number.TryGetInt32(out var whole) && whole > 0 ? whole : throw invalid;
            case { ValueKind: JsonValueKind.String } str:
                var text = str.GetString()?.Trim();
                if (string.Equals(text, BuiltIn, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                var digits = text is ['v' or 'V', .. var rest] ? rest : text;
                return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed > 0 ? parsed : throw invalid;
            default:
                throw invalid;
        }
    }

    // A built-in a caller names: a built-in@ ref, and the current one. The write checks it again; this names the MCP argument in the error.
    public static void CurrentBuiltIn(string builtIn, string currentHash, string argument)
    {
        if (!PromptVersionRef.TryParse(builtIn, out var parsed) || parsed.BuiltIn is null)
        {
            throw ApiException.Validation($"{argument} names a built-in as built-in@ and 8 characters, such as built-in@1a2b3c4d: pass update.built_in from prompts.", argument);
        }

        if (builtIn != PromptVersionRef.OfBuiltIn(currentHash).ToString())
        {
            throw ApiException.Conflict("The built-in changed since you read it. Read the prompt again with prompts, then retry.", argument);
        }
    }

    // "v3", or built-in for null.
    public static string Label(int? version) => version is { } number ? $"v{number}" : BuiltIn;

    // A status, stage or warning kind as camelCase on the wire.
    public static string Wire(Enum value) => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}
