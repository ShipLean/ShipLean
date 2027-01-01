using System.Globalization;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.WorkItems;

// A Feature's measure as one line of text. History, the brief and the demo data all show this line.
public static class FeatureMeasureText
{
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
        return $"{line} · result {result.Value} on {result.On.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}{met}";
    }
}
