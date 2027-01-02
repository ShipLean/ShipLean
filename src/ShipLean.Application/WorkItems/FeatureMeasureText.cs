using System.Globalization;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.WorkItems;

// A Feature's measure as one line of text. History, the brief and the demo data all show this line.
public static class FeatureMeasureText
{
    private const string ResultMark = " · result ";

    public static string Line(FeatureMeasure measure)
    {
        var line = $"{measure.What} · today {measure.Today} · target {measure.Target} · by {measure.By} · from {measure.Source}";
        if (measure.Result is not { } result)
        {
            return line;
        }

        var met = result.Met switch
        {
            true => ", met",
            false => ", not met",
            null => "",
        };
        return $"{line}{ResultMark}{result.Value} on {result.On.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}{met}";
    }

    // The result as a line holds it, or null when the line has none. It is the last part.
    public static string? ResultIn(string line)
        => line.LastIndexOf(ResultMark, StringComparison.Ordinal) is var at and >= 0 ? line[at..] : null;
}
