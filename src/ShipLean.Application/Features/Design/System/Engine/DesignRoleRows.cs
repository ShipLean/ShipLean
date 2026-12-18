using ShipLean.Contracts.Design;

namespace ShipLean.Application.Features.Design;

internal static class DesignRoleRows
{
    public static IReadOnlyList<DesignRoleDto> Build(DesignReadContext ctx)
        => [.. DesignRoleSpecs.Rows.Where(spec => ctx.IsMapped(spec.Role)).Select(spec => Row(ctx, spec))];

    private static DesignRoleDto Row(DesignReadContext ctx, DesignRoleSpec spec)
    {
        var light = Lowest(ctx, spec, false);
        var dark = Lowest(ctx, spec, true);
        var computed = new[] { light, dark }.Where(c => c is not null).ToList();
        var passes = Passes(spec.Needs, computed);
        var surface = spec.Surfaces.FirstOrDefault();
        return new DesignRoleDto(
            spec.Role, spec.Description, spec.Optional, ctx.TokenOf(spec.Role)!, ctx.Value(spec.Role, false), ctx.Value(spec.Role, true), spec.IsBackground,
            surface is null ? null : ctx.Value(surface, false), surface is null ? null : ctx.Value(surface, true), light, dark, spec.Needs, passes);
    }

    // False when a computed contrast is under the need, true when both themes are computed and reach it, else null.
    private static bool? Passes(decimal? needs, List<decimal?> computed)
    {
        if (needs is null || computed.Count == 0)
        {
            return null;
        }

        if (computed.Any(c => c < needs))
        {
            return false;
        }

        return computed.Count == 2 ? true : null;
    }

    // The lowest contrast over the surfaces the role is drawn on; null when it has none or a colour can't be read.
    private static decimal? Lowest(DesignReadContext ctx, DesignRoleSpec spec, bool dark)
    {
        var ratios = spec.Surfaces.Where(ctx.IsMapped).Select(surface => ctx.Contrast(spec.Role, surface, dark)).Where(r => r is not null).ToList();
        return ratios.Count == 0 ? null : ratios.Min();
    }
}
