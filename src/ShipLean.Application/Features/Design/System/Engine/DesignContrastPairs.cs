namespace ShipLean.Application.Features.Design;

// The pairs check 1.8 measures: the required ones always, the optional ones when the repository maps both roles.
internal static class DesignContrastPairs
{
    public static IEnumerable<(string Role, string Surface, decimal Needs)> For(DesignReadContext ctx)
    {
        foreach (var spec in DesignRoleSpecs.Rows.Where(r => r.Needs is not null))
        {
            foreach (var surface in spec.Surfaces)
            {
                var optional = spec.Optional || DesignRoleSpecs.Optional.Contains(surface);
                if (!optional || (ctx.IsMapped(spec.Role) && ctx.IsMapped(surface)))
                {
                    yield return (spec.Role, surface, spec.Needs!.Value);
                }
            }
        }

        if (ctx.IsMapped("muted"))
        {
            yield return ("foreground", "muted", 4.5m);
            yield return ("muted-foreground", "muted", 4.5m);
        }
    }
}
