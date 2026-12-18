namespace ShipLean.Application.Features.Design;

// The order, descriptions and surfaces of design/screens/design-data.js, with muted after border.
internal static class DesignRoleSpecs
{
    public const string FontBody = "font-body";
    public const string FontMono = "font-mono";

    public static readonly IReadOnlyList<DesignRoleSpec> Rows =
    [
        new("background", "Page background", false, true, null),
        new("card", "Panels, cards, tables", false, true, null),
        new("foreground", "Main text", false, false, 4.5m, "background", "card"),
        new("muted-foreground", "Secondary text", false, false, 4.5m, "background", "card"),
        new("border", "Dividers and edges", false, true, null),
        new("muted", "Quiet background", true, true, null),
        new("primary", "Main action", false, false, 3m, "background", "card"),
        new("primary-foreground", "Text on primary", false, false, 4.5m, "primary"),
        new("destructive", "Delete, error", false, false, 3m, "background", "card"),
        new("success", "Done, healthy", false, false, 3m, "background", "card"),
        new("warning", "Needs attention", false, false, 3m, "background", "card"),
        new("ring", "Focus ring", false, false, 3m, "background", "card"),
        new("accent", "Hover or selected background", true, true, null),
        new("accent-foreground", "Text on accent", true, false, 4.5m, "accent"),
    ];

    public static readonly IReadOnlyList<string> Required =
    [
        .. Rows.Where(r => !r.Optional).Select(r => r.Role), FontBody, FontMono,
    ];

    public static readonly IReadOnlyList<string> Optional = [.. Rows.Where(r => r.Optional).Select(r => r.Role)];
}
