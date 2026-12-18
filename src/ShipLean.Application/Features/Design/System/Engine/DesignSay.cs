using System.Globalization;

namespace ShipLean.Application.Features.Design;

// Number and list wording for the Found sentences. Always the invariant culture.
internal static class DesignSay
{
    public static string Num(int value) => value.ToString(CultureInfo.InvariantCulture);

    public static string Num(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    public static string List(IEnumerable<string> items, int max = 4)
    {
        var all = items.ToList();
        var shown = all.Take(max).ToList();
        var text = string.Join(", ", shown);
        return all.Count > max ? $"{text} and {Num(all.Count - max)} more" : text;
    }

    public static string Plural(int count, string one, string many) => $"{Num(count)} {(count == 1 ? one : many)}";

    public static DesignCheckResult Pass(string id, string found) => new(id, Contracts.Design.DesignCheckState.Pass, found);

    public static DesignCheckResult Fail(string id, string found) => new(id, Contracts.Design.DesignCheckState.Fail, found);

    public static DesignCheckResult Claimed(string id, string found) => new(id, Contracts.Design.DesignCheckState.Claimed, found);

    public static DesignCheckResult NotReported(string id, string found) => new(id, Contracts.Design.DesignCheckState.NotReported, found);
}
