namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The fields a change touches, in order. A field whose value stays the same is not one of them.
public sealed class SettingChanges
{
    private readonly List<SettingChangeLine> _lines = [];

    public IReadOnlyList<SettingChangeLine> Lines => _lines;

    public void Add(string field, string? from, string? to)
    {
        var (before, after) = (Shown(from), Shown(to));
        if (before != after)
        {
            _lines.Add(new SettingChangeLine(field, before, after));
        }
    }

    public void Add(string field, bool from, bool to) => Add(field, from ? "on" : "off", to ? "on" : "off");

    private static string Shown(string? value) => string.IsNullOrEmpty(value) ? "none" : value;
}
