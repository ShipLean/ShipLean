using System.Text.Json;
using ShipLean.Contracts.Errors;

namespace ShipLean.WebApi.Features.Mcp.Errors;

// Why a call's arguments don't fit the tool's input schema: a required name missing, a value of the wrong JSON type, a name
// the schema doesn't define. ToolErrorFilter asks it only after binding threw, so a tool's own ArgumentException or
// JsonException on arguments that fit stays internal_error. The answer is a validation error naming the parameter (or the
// property inside a list element, such as `items[0].title`) and the type the schema expects, and the unknown names, because
// a misspelled name is the usual cause of a missing one.
public static class ToolArgumentCheck
{
    // A list of a thousand bad items is one mistake made a thousand times: the first few say what it is.
    private const int WrongNamed = 10;

    // The validation error for these arguments, or null when they fit the schema.
    public static ApiException? Check(string tool, JsonElement schema, IDictionary<string, JsonElement>? arguments)
    {
        arguments ??= new Dictionary<string, JsonElement>();
        var properties = schema.ValueKind == JsonValueKind.Object && schema.TryGetProperty("properties", out var p) && p.ValueKind == JsonValueKind.Object
            ? p.EnumerateObject().ToDictionary(property => property.Name, property => property.Value, StringComparer.Ordinal)
            : new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var required = schema.ValueKind == JsonValueKind.Object && schema.TryGetProperty("required", out var r) && r.ValueKind == JsonValueKind.Array
            ? r.EnumerateArray().Where(name => name.ValueKind == JsonValueKind.String).Select(name => name.GetString()!).ToList()
            : [];

        var missing = required.Where(name => !arguments.TryGetValue(name, out var value) || (value.ValueKind == JsonValueKind.Null && !Fits(properties.GetValueOrDefault(name), value))).ToList();
        var wrong = arguments.Where(argument => properties.ContainsKey(argument.Key) && !missing.Contains(argument.Key))
            .SelectMany(argument => Wrong(argument.Key, properties[argument.Key], argument.Value)).ToList();
        var unknown = arguments.Keys.Where(name => !properties.ContainsKey(name)).ToList();
        if (missing.Count == 0 && wrong.Count == 0 && unknown.Count == 0)
        {
            return null;
        }

        var sentences = new List<string>();
        sentences.AddRange(missing.Select(name => $"{tool} needs `{name}` ({Describe(properties.GetValueOrDefault(name))})."));
        sentences.AddRange(wrong.Take(WrongNamed).Select(w => $"`{w.Path}` must be {Describe(w.Schema)}, not {KindName(w.Kind)}."));
        if (wrong.Count > WrongNamed)
        {
            sentences.Add($"{wrong.Count - WrongNamed} more values have the wrong type.");
        }
        if (unknown.Count > 0)
        {
            sentences.Add($"Unknown argument{(unknown.Count == 1 ? "" : "s")}: {string.Join(", ", unknown.Select(name => $"`{name}`"))}.");
        }
        var field = missing.Concat(wrong.Select(w => w.Path)).Concat(unknown).First();
        return ApiException.Validation(string.Join(" ", sentences), field);
    }

    // The value itself when its type is wrong; else each wrongly typed property inside it, at any depth, by its path.
    private static IEnumerable<(string Path, JsonElement Schema, JsonValueKind Kind)> Wrong(string path, JsonElement schema, JsonElement value)
    {
        if (!Fits(schema, value))
        {
            return [(path, schema, value.ValueKind)];
        }
        if (value.ValueKind == JsonValueKind.Array && schema.TryGetProperty("items", out var items))
        {
            return value.EnumerateArray().SelectMany((element, i) => Wrong($"{path}[{i}]", items, element));
        }
        if (value.ValueKind == JsonValueKind.Object && schema.TryGetProperty("properties", out var properties))
        {
            // Binding ignores the case of a property's name, so this does too.
            return value.EnumerateObject().SelectMany(sent => properties.EnumerateObject()
                .Where(property => string.Equals(property.Name, sent.Name, StringComparison.OrdinalIgnoreCase))
                .SelectMany(property => Wrong($"{path}.{sent.Name}", property.Value, sent.Value)));
        }
        return [];
    }

    // Whether the value has one of the JSON types the property's schema allows; a schema with no type allows anything.
    private static bool Fits(JsonElement property, JsonElement value)
    {
        var types = Types(property);
        if (types.Count == 0)
        {
            return true;
        }
        var fits = types.Any(type => type switch
        {
            "string" => value.ValueKind == JsonValueKind.String,
            "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
            "number" => value.ValueKind == JsonValueKind.Number,
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            "array" => value.ValueKind == JsonValueKind.Array,
            "object" => value.ValueKind == JsonValueKind.Object,
            "null" => value.ValueKind == JsonValueKind.Null,
            _ => true,
        });
        if (fits && value.ValueKind == JsonValueKind.Array && property.TryGetProperty("items", out var items))
        {
            return value.EnumerateArray().All(element => Fits(items, element));
        }
        return fits;
    }

    // "string", "integer", "array of string", "string or integer"; null is left out, since a wrong value is never refused for being null.
    private static string Describe(JsonElement property)
    {
        var types = Types(property).Where(type => type != "null").ToList();
        if (types.Count == 0)
        {
            return "any JSON value";
        }
        return string.Join(" or ", types.Select(type => type == "array" && property.TryGetProperty("items", out var items) && Types(items).Where(t => t != "null").ToList() is { Count: > 0 } itemTypes
            ? $"array of {string.Join(" or ", itemTypes)}"
            : type));
    }

    // The "type" keyword as a list: "type": "string" or "type": ["array", "null"].
    private static List<string> Types(JsonElement property)
    {
        if (property.ValueKind != JsonValueKind.Object || !property.TryGetProperty("type", out var type))
        {
            return [];
        }
        return type.ValueKind switch
        {
            JsonValueKind.String => [type.GetString()!],
            JsonValueKind.Array => type.EnumerateArray().Where(t => t.ValueKind == JsonValueKind.String).Select(t => t.GetString()!).ToList(),
            _ => [],
        };
    }

    private static string KindName(JsonValueKind kind) => kind switch
    {
        JsonValueKind.String => "a string",
        JsonValueKind.Number => "a number",
        JsonValueKind.True or JsonValueKind.False => "a boolean",
        JsonValueKind.Array => "an array",
        JsonValueKind.Object => "an object",
        JsonValueKind.Null => "null",
        _ => "that value",
    };
}
