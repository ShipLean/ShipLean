using System.Text.Json;
using ShipLean.Contracts.Errors;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// Setting values as the settings tools write and read them: enum names in snake_case, matched whatever their case or separators.
internal static class SettingsWire
{
    public static string Of(Enum value) => JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString());

    public static T Parse<T>(string? text, string field)
        where T : struct, Enum
    {
        var wanted = Letters(text);
        var matches = Enum.GetValues<T>().Where(value => Letters(value.ToString()) == wanted).ToList();
        return matches.Count == 1 ? matches[0] : throw ApiException.Validation($"\"{text}\" is not one of: {string.Join(", ", Enum.GetValues<T>().Select(value => Of(value)))}.", field);
    }

    private static string Letters(string? text) => new string([.. (text ?? string.Empty).Where(char.IsLetter)]).ToLowerInvariant();
}
