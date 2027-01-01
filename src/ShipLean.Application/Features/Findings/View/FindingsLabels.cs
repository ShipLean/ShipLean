using System.Globalization;

namespace ShipLean.Application.Features.Findings.View;

// The words and numbers of the Findings page (K6). Thousands take a comma, percentages round half away from zero.
internal static class FindingsLabels
{
    public const string Period = "Last 28 days, compared with the 28 before";

    private const char Minus = '\u2212';
    private const string NoPeople = "–";

    public static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

    public static string Installations(int count, string? chosen) => chosen ?? AllInstallations(count);

    private static string AllInstallations(int count) => count switch
    {
        0 => "no installations",
        1 => "1 installation",
        _ => $"all {Number(count)} installations",
    };

    public static string Installation(string name, bool isNew) => isNew ? $"{name}, new this week" : name;

    public static string? ActivePeople(int people) => people switch
    {
        0 => null,
        1 => "1 active person",
        _ => $"{Number(people)} active people",
    };

    public static string People(int people, int activePeople)
        => people == 0 ? NoPeople : $"{Number(people)} ({Number(Percent(people, activePeople))}%)";

    public static string? PeopleLong(int people, int activePeople)
    {
        var noun = people == 1 ? "person" : "people";
        return people == 0 ? null : $"{Number(people)} {noun} ({Number(Percent(people, activePeople))}%)";
    }

    public static string Change(int uses, int usesBefore)
    {
        if (usesBefore == 0)
        {
            return "New";
        }
        var percent = Percent(uses - usesBefore, usesBefore);
        return percent switch
        {
            > 0 => $"+{Number(percent)}%",
            < 0 => $"{Minus}{Number(-percent)}%",
            _ => "0%",
        };
    }

    // Null when every name is shown.
    public static string? NamesNote(int shown, int total) => total > shown ? $"{Number(shown)} of {Number(total)} names" : null;

    public static string AgentsTotal(int calls) => $"{Number(calls)} tool {(calls == 1 ? "call" : "calls")} in the same 28 days";

    public static string AgentCalls(int calls, int total) => $"{Number(calls)} ({Number(Percent(calls, total))}%)";

    // Against the largest row, one decimal.
    public static double BarPercent(int calls, int largest) => (double)Math.Round(100m * calls / largest, 1, MidpointRounding.AwayFromZero);

    // Nothing of nothing is 0%.
    private static int Percent(int part, int whole) => whole == 0 ? 0 : (int)Math.Round(100m * part / whole, MidpointRounding.AwayFromZero);
}
