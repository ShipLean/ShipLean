using System.Text.Json;
using System.Text.RegularExpressions;

namespace ShipLean.Application.Features.Shell;

// What the `tours` preference may hold: { "<tourId>": <versionSeen> }.
public static partial class TourSeenRules
{
    private const int MaxTours = 200;
    private const int MaxIdLength = 64;

    public static bool IsValid(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            return false;
        }
        var ids = new HashSet<string>(StringComparer.Ordinal);
        return value.EnumerateObject().All(tour => ids.Count < MaxTours && ids.Add(tour.Name) && IsId(tour.Name) && IsVersion(tour.Value));
    }

    private static bool IsId(string id) => id.Length <= MaxIdLength && KebabCase().IsMatch(id);

    private static bool IsVersion(JsonElement version)
        => version.ValueKind == JsonValueKind.Number && version.TryGetInt32(out var number) && number >= 1;

    [GeneratedRegex(@"\A[a-z0-9]+(-[a-z0-9]+)*\z", RegexOptions.NonBacktracking)]
    private static partial Regex KebabCase();
}
