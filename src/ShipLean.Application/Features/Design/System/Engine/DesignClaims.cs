using static ShipLean.Application.Features.Design.DesignSay;

namespace ShipLean.Application.Features.Design;

// Checks only a person can judge, and the ones ShipLean doesn't run yet.
internal static class DesignClaims
{
    public static DesignCheckResult Claim(string id, int tier, int claimedTier, string claimed)
        => claimedTier >= tier
            ? Claimed(id, claimed)
            : NotReported(id, $"A person has to judge this. Claim tier {Num(tier)} in the manifest once it’s true");

    public static IEnumerable<DesignCheckResult> Run(DesignReadContext ctx)
    {
        const string notYet = "ShipLean doesn’t check this yet";
        yield return NotReported("3.1", notYet);
        yield return NotReported("3.2", notYet);
        foreach (var id in new[] { "3.3", "3.4", "3.5" })
        {
            yield return Claim(id, 3, ctx.Manifest.Tier, $"The manifest claims tier {Num(ctx.Manifest.Tier)}");
        }

        foreach (var id in new[] { "4.1", "4.2", "4.3", "4.4", "4.5", "4.6" })
        {
            yield return NotReported(id, "ShipLean doesn’t read CI results yet");
        }
    }
}
