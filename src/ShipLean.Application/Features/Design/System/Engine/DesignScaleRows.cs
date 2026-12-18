using ShipLean.Contracts.Design;

namespace ShipLean.Application.Features.Design;

internal static class DesignScaleRows
{
    public static DesignScalesDto Build(DesignReadContext ctx)
        => new(Tokens(ctx, "type"), Tokens(ctx, "space"), Tokens(ctx, "radius"), Tokens(ctx, "shadow"));

    private static IReadOnlyList<DesignScaleTokenDto> Tokens(DesignReadContext ctx, string key)
    {
        if (!ctx.Manifest.Scales.TryGetValue(key, out var list))
        {
            return [];
        }

        return [.. list.Select(token =>
        {
            var value = ctx.Tokens?.Resolve(token, false);
            return new DesignScaleTokenDto(token, value, DesignSizes.Px(value));
        })];
    }
}
