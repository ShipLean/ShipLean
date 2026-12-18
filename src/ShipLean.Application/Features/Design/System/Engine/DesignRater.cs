using ShipLean.Contracts.Design;

namespace ShipLean.Application.Features.Design;

internal static class DesignRater
{
    public static DesignReading Rate(DesignManifest manifest, DesignFiles files)
    {
        var ctx = new DesignReadContext(manifest, files);
        var results = DesignTokenChecks.Run(ctx).Concat(DesignReferenceChecks.Run(ctx)).Concat(DesignClaims.Run(ctx)).ToDictionary(r => r.Id);
        var checks = DesignCheckCatalogue.All.Select(info => results[info.Id]).ToList();
        var readmePath = ctx.HasFile(DesignRules.ReadmePath) ? DesignRules.ReadmePath : null;
        var readme = readmePath is null ? null : ctx.Text(readmePath);
        return new DesignReading(
            manifest.Name, DesignLook.From(readme), Tier(checks), manifest.Tier, DesignRoleRows.Build(ctx), DesignScaleRows.Build(ctx),
            ctx.Value(DesignRoleSpecs.FontBody, false), ctx.Value(DesignRoleSpecs.FontMono, false), DesignLogoRows.Build(ctx), checks,
            manifest.Tokens, ctx.Text(manifest.Tokens) ?? string.Empty, readmePath, readme, [.. ctx.ScreenFolders]);
    }

    // The highest tier where it and every tier below it hold only Pass and Claimed.
    private static int Tier(IReadOnlyList<DesignCheckResult> checks)
    {
        var states = checks.ToDictionary(c => c.Id, c => c.State);
        var tier = 0;
        foreach (var info in DesignCheckCatalogue.Tiers)
        {
            if (!info.Checks.All(c => states[c.Id] is DesignCheckState.Pass or DesignCheckState.Claimed))
            {
                break;
            }

            tier++;
        }

        return tier;
    }
}
