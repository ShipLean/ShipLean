namespace ShipLean.Application.Features.Design;

// The tiers and checks of docs/design-system.md, with the names of design/screens/design-data.js. Rule text ends in a full stop.
public static class DesignCheckCatalogue
{
    public static readonly IReadOnlyList<DesignTierInfo> Tiers =
    [
        new("DS1", "Tokens", "One file gives an agent the look",
        [
            new("1.1", "Manifest", "design/design-system.json exists, parses, and every path in it exists."),
            new("1.2", "Front door", "design/README.md says the look in a paragraph and holds the colour-use rules, the contrast table and the file table."),
            new("1.3", "Plain CSS", "The tokens file is plain CSS custom properties on :root, with no @theme, no preprocessor and no build step."),
            new("1.4", "Both themes", "Light is on :root; dark is under prefers-color-scheme and under data-theme=\"dark\", so a page can force either."),
            new("1.5", "Roles covered", "roles names a token for every required role."),
            new("1.6", "Scales covered", "scales lists at least 4 type, 4 space and 1 radius token, and a shadow list (it may be empty)."),
            new("1.7", "Values can be read", "Every token in roles and scales exists in the tokens file and resolves to a literal in both themes. Sizes are in px."),
            new("1.8", "Contrast", "In both themes, text roles pass 4.5:1 on their surfaces, and primary, destructive, success, warning and ring pass 3:1."),
            new("1.9", "Agent pointer", "AGENTS.md points UI work at design/README.md."),
        ]),
        new("DS2", "Reference", "An agent can see the product",
        [
            new("2.1", "Logo", "Mark and lockup SVGs for light and dark, a mono mark and a favicon."),
            new("2.2", "Current screens", "screens names at least one folder, every folder exists, and each holds screenshots of the built app."),
            new("2.3", "Both themes", "Every screenshot has a light and a dark picture."),
            new("2.4", "Main screens covered", "The folders cover the product's main screens. ShipLean can't check this, so the repository claims it."),
        ]),
        new("DS3", "Components", "An agent reuses the kit",
        [
            new("3.1", "Inventory", "design/components.md lists each control with its code path, usage line, variants and sizes, and every code path exists."),
            new("3.2", "Gallery", "design/components.html renders every control in every state, in light and dark."),
            new("3.3", "Usage rules", "The inventory says when to use what."),
            new("3.4", "Tokens only", "Kit code uses tokens, with no raw hex or number font sizes."),
            new("3.5", "Motion and density", "Where it matters, the rules for transitions, pressed feedback and density are written down."),
        ]),
        new("DS4", "Enforced", "CI keeps it true",
        [
            new("4.1", "Lint bans raw primitives", "Lint rules ban raw primitives and values outside the kit."),
            new("4.2", "No silent opt-outs", "A test fails if a file disables those rules."),
            new("4.3", "Token sync", "CI proves each app theme has the same values as the tokens file."),
            new("4.4", "Contrast in CI", "The contrast table is computed, not typed."),
            new("4.5", "Parity", "Screenshot tests compare the built screens with the pictures in screens, in both themes."),
            new("4.6", "Usage lines compile", "The usage lines in components.md are type-checked."),
        ]),
    ];

    public static IEnumerable<DesignCheckInfo> All => Tiers.SelectMany(tier => tier.Checks);

    public static DesignCheckInfo? Find(string id) => All.FirstOrDefault(check => check.Id == id);
}
