using ShipLean.Contracts.Design;
using Shouldly;

namespace ShipLean.UnitTest.Design.Engine;

[TestFixture]
public class DesignRatingTests
{
    private const string Manifest = "design/design-system.json";
    private const string Tokens = "design/tokens.css";

    private static DesignTestRepo Aurora() => DesignTestRepo.Aurora();

    [Test]
    public void Rate_WhenGivenAurora_ShouldEarnDs2WithEveryCatalogueCheck()
    {
        var reading = Aurora().Rate();

        reading.Tier.ShouldBe(2);
        reading.ClaimedTier.ShouldBe(2);
        reading.Checks.Select(c => c.Id).ShouldBe(["1.1", "1.2", "1.3", "1.4", "1.5", "1.6", "1.7", "1.8", "1.9", "2.1", "2.2", "2.3", "2.4", "3.1", "3.2", "3.3", "3.4", "3.5", "4.1", "4.2", "4.3", "4.4", "4.5", "4.6"]);
        reading.Checks.Where(c => c.Id.StartsWith("1.") || c.Id.StartsWith("2.")).Select(c => c.State).ShouldAllBe(s => s == DesignCheckState.Pass || s == DesignCheckState.Claimed);
    }

    [Test]
    public void Rate_WhenAFileIsMissing_ShouldFailCheck11AndNameIt()
    {
        var check = Aurora().Remove("design/logo/mono.svg").Check("1.1");

        check.State.ShouldBe(DesignCheckState.Fail);
        check.Found.ShouldContain("design/logo/mono.svg");
    }

    [Test]
    public void Rate_WhenEveryNamedPathExists_ShouldPassCheck11()
    {
        Aurora().State("1.1").ShouldBe(DesignCheckState.Pass);
    }

    [Test]
    public void Rate_WhenTheReadmeDoesNotNameTheTokens_ShouldFailCheck12()
    {
        Aurora().Set("design/README.md", "# Aurora\n\nNothing here.").State("1.2").ShouldBe(DesignCheckState.Fail);
        Aurora().State("1.2").ShouldBe(DesignCheckState.Pass);
    }

    [Test]
    public void Rate_WhenThereIsNoReadme_ShouldFailCheck12()
    {
        Aurora().Remove("design/README.md").State("1.2").ShouldBe(DesignCheckState.Fail);
    }

    [Test]
    public void Rate_WhenTheTokensUseTheme_ShouldFailCheck13ButStillShowColours()
    {
        var reading = Aurora().Edit(Tokens, ":root {", "@theme { --color-extra: #fff; }\n:root {").Rate();

        reading.Checks.Single(c => c.Id == "1.3").State.ShouldBe(DesignCheckState.Fail);
        reading.Checks.Single(c => c.Id == "1.3").Found.ShouldContain("@theme");
        reading.Roles.ShouldNotBeEmpty();
    }

    [Test]
    public void Rate_WhenTheTokensArePlainCss_ShouldPassCheck13()
    {
        Aurora().State("1.3").ShouldBe(DesignCheckState.Pass);
    }

    [Test]
    public void Rate_WhenTheMediaQueryIsNotGuarded_ShouldFailCheck14()
    {
        var check = Aurora().Edit(Tokens, ":root:not([data-theme=\"light\"])", ":root").Check("1.4");

        check.State.ShouldBe(DesignCheckState.Fail);
        check.Found.ShouldContain("data-theme");
    }

    [Test]
    public void Rate_WhenDarkNamesDiffer_ShouldFailCheck14AndNameThem()
    {
        var check = Aurora().Edit(Tokens, "    --color-warn: #fbbf24;\n", string.Empty).Check("1.4");

        check.State.ShouldBe(DesignCheckState.Fail);
        check.Found.ShouldContain("--color-warn");
    }

    [Test]
    public void Rate_WhenBothDarkRulesMatch_ShouldPassCheck14()
    {
        Aurora().State("1.4").ShouldBe(DesignCheckState.Pass);
    }

    [Test]
    public void Rate_WhenARequiredRoleIsMissing_ShouldFailCheck15()
    {
        var check = Aurora().Edit(Manifest, "\"ring\": \"--color-ring\",", string.Empty).Check("1.5");

        check.State.ShouldBe(DesignCheckState.Fail);
        check.Found.ShouldContain("ring");
    }

    [Test]
    public void Rate_WhenAccentHasNoForeground_ShouldFailCheck15()
    {
        var check = Aurora().Edit(Manifest, "\"accent-foreground\": \"--color-text\",", string.Empty).Check("1.5");

        check.State.ShouldBe(DesignCheckState.Fail);
        check.Found.ShouldContain("accent-foreground");
    }

    [Test]
    public void Rate_WhenEveryRequiredRoleIsMapped_ShouldPassCheck15()
    {
        Aurora().State("1.5").ShouldBe(DesignCheckState.Pass);
    }

    [Test]
    public void Rate_WhenTheScalesAreShort_ShouldFailCheck16()
    {
        var check = Aurora().Edit(Manifest, "[\"--space-1\", \"--space-2\", \"--space-3\", \"--space-4\"]", "[\"--space-1\"]").Check("1.6");

        check.State.ShouldBe(DesignCheckState.Fail);
        check.Found.ShouldContain("1 space");
    }

    [Test]
    public void Rate_WhenTheScalesAreCounted_ShouldPassCheck16()
    {
        Aurora().Check("1.6").State.ShouldBe(DesignCheckState.Pass);
    }

    [Test]
    public void Rate_WhenATokenIsNotALiteral_ShouldFailCheck17()
    {
        var check = Aurora().Edit(Tokens, "--color-primary: #0b6b5d;", "--color-primary: calc(1 + 1);").Check("1.7");

        check.State.ShouldBe(DesignCheckState.Fail);
        check.Found.ShouldContain("--color-primary");
    }

    [Test]
    public void Rate_WhenASizeIsNotInPx_ShouldFailCheck17()
    {
        var check = Aurora().Edit(Tokens, "--text-sm: 14px;", "--text-sm: 0.875rem;").Check("1.7");

        check.State.ShouldBe(DesignCheckState.Fail);
        check.Found.ShouldContain("--text-sm");
    }

    [Test]
    public void Rate_WhenEveryTokenIsALiteral_ShouldPassCheck17()
    {
        Aurora().State("1.7").ShouldBe(DesignCheckState.Pass);
    }

    [Test]
    public void Rate_WhenAPairIsTooLight_ShouldFailCheck18WithTheRatio()
    {
        var check = Aurora().Edit(Tokens, "--color-muted: #4a5568;", "--color-muted: #cccccc;").Check("1.8");

        check.State.ShouldBe(DesignCheckState.Fail);
        check.Found.ShouldContain("muted-foreground on background");
        check.Found.ShouldContain(":1 in light");
    }

    [Test]
    public void Rate_WhenEveryPairPasses_ShouldPassCheck18AndNameTheColoursTooLightForText()
    {
        var check = Aurora().Edit(Tokens, "--color-ring: var(--color-primary);", "--color-ring: #2a9d8f;").Check("1.8");

        check.State.ShouldBe(DesignCheckState.Pass);
        check.Found.ShouldContain("Too light for text: ring");
    }

    [Test]
    public void Rate_WhenNoPairFailsButOneCannotBeComputed_ShouldNotReportCheck18()
    {
        var check = Aurora().Edit(Tokens, "--color-bg: #f7fafc;", "--color-bg: oklch(98% 0 0);").Check("1.8");

        check.State.ShouldBe(DesignCheckState.NotReported);
    }

    [Test]
    public void Rate_WhenAgentsNamesTheReadme_ShouldPassCheck19()
    {
        Aurora().State("1.9").ShouldBe(DesignCheckState.Pass);
    }

    [Test]
    public void Rate_WhenAgentsDoesNotNameTheReadme_ShouldFailCheck19()
    {
        Aurora().Set("AGENTS.md", "# Aurora\n").State("1.9").ShouldBe(DesignCheckState.Fail);
        Aurora().Remove("AGENTS.md").State("1.9").ShouldBe(DesignCheckState.Fail);
    }

    [Test]
    public void Rate_WhenALockupHoldsLiveText_ShouldFailCheck21()
    {
        var check = Aurora().Set("design/logo/lockup-light.svg", "<svg><text>Aurora</text></svg>").Check("2.1");

        check.State.ShouldBe(DesignCheckState.Fail);
        check.Found.ShouldContain("design/logo/lockup-light.svg");
    }

    [Test]
    public void Rate_WhenALogoKeyIsMissing_ShouldFailCheck21()
    {
        var check = Aurora().Edit(Manifest, "\"favicon\": \"design/logo/favicon.svg\"", "\"other\": \"x.svg\"").Check("2.1");

        check.State.ShouldBe(DesignCheckState.Fail);
        check.Found.ShouldContain("favicon");
    }

    [Test]
    public void Rate_WhenTheLogosAreOutlined_ShouldPassCheck21()
    {
        Aurora().State("2.1").ShouldBe(DesignCheckState.Pass);
    }

    [Test]
    public void Rate_WhenAScreensFolderIsMissing_ShouldFailCheck22()
    {
        Aurora().RemoveFolder("design/screens").State("2.2").ShouldBe(DesignCheckState.Fail);
    }

    [Test]
    public void Rate_WhenTheScreensFolderHoldsPictures_ShouldPassCheck22()
    {
        Aurora().State("2.2").ShouldBe(DesignCheckState.Pass);
    }

    [Test]
    public void Rate_WhenTheScreensFolderIsWrittenWithATrailingSlash_ShouldPassCheck22()
    {
        Aurora().Edit(Manifest, "\"design/screens\"", "\"design/screens/\"").State("2.2").ShouldBe(DesignCheckState.Pass);
    }

    [Test]
    public void Rate_WhenAPictureHasNoPair_ShouldFailCheck23AndNameIt()
    {
        var check = Aurora().Remove("design/screens/home-dark.png").Check("2.3");

        check.State.ShouldBe(DesignCheckState.Fail);
        check.Found.ShouldContain("design/screens/home-light.png");
    }

    [Test]
    public void Rate_WhenEveryPictureHasItsPair_ShouldPassCheck23()
    {
        Aurora().State("2.3").ShouldBe(DesignCheckState.Pass);
    }

    [Test]
    public void Rate_WhenTheManifestClaimsTier2_ShouldClaimCheck24()
    {
        Aurora().State("2.4").ShouldBe(DesignCheckState.Claimed);
    }

    [Test]
    public void Rate_WhenTheManifestClaimsLessThanTier2_ShouldNotReportCheck24AndStopAtDs1()
    {
        var reading = Aurora().Edit(Manifest, "\"tier\": 2", "\"tier\": 1").Rate();

        reading.Checks.Single(c => c.Id == "2.4").State.ShouldBe(DesignCheckState.NotReported);
        reading.Checks.Single(c => c.Id == "2.4").Found.ShouldContain("Claim tier 2");
        reading.Tier.ShouldBe(1);
    }

    [Test]
    public void Rate_WhenTierIs3_ShouldClaimChecks33To35AndLeave31NotReported()
    {
        var reading = Aurora().Edit(Manifest, "\"tier\": 2", "\"tier\": 3").Rate();

        reading.Checks.Where(c => c.Id is "3.3" or "3.4" or "3.5").Select(c => c.State).ShouldAllBe(s => s == DesignCheckState.Claimed);
        reading.Checks.Single(c => c.Id == "3.1").State.ShouldBe(DesignCheckState.NotReported);
        reading.Checks.Single(c => c.Id == "3.1").Found.ShouldBe("ShipLean doesn’t check this yet");
        reading.Tier.ShouldBe(2);
    }

    [Test]
    public void Rate_WhenTierIsBelow3_ShouldNotReportChecks33To35()
    {
        var checks = Aurora().Rate().Checks.Where(c => c.Id is "3.3" or "3.4" or "3.5").ToList();

        checks.Select(c => c.State).ShouldAllBe(s => s == DesignCheckState.NotReported);
        checks.Select(c => c.Found).ShouldAllBe(f => f.StartsWith("A person has to judge this"));
    }

    [Test]
    public void Rate_WhenTheCiChecksAreAsked_ShouldNotReportThem()
    {
        var checks = Aurora().Rate().Checks.Where(c => c.Id.StartsWith("4.")).ToList();

        checks.Select(c => c.State).ShouldAllBe(s => s == DesignCheckState.NotReported);
        checks.Select(c => c.Found).ShouldAllBe(f => f == "ShipLean doesn’t read CI results yet");
    }

    [Test]
    public void Rate_WhenTheListingIsTruncated_ShouldNotReportChecksThatNeedAnAbsentPath()
    {
        var repo = Aurora().Remove("design/logo/mono.svg").Remove("AGENTS.md").RemoveFolder("design/screens").Truncate();

        foreach (var id in new[] { "1.1", "1.9", "2.1", "2.2" })
        {
            repo.State(id).ShouldBe(DesignCheckState.NotReported);
        }
    }

    [Test]
    public void Rate_WhenGivenAurora_ShouldGiveRolesInTheOrderOfTheStandardAndOneLogoPerKey()
    {
        var reading = Aurora().Rate();

        reading.Roles.Select(r => r.Role).Take(6).ShouldBe(["background", "card", "foreground", "muted-foreground", "border", "primary"]);
        reading.Logos.Select(l => l.Key).ShouldBe(["mark", "mark-dark", "lockup-light", "lockup-dark", "mono", "favicon"]);
        reading.Logos.ShouldAllBe(l => l.DataUri != null && l.DataUri.StartsWith("data:image/svg+xml;base64,", StringComparison.Ordinal));
        reading.Look.ShouldNotBeNullOrEmpty();
        reading.Look.Length.ShouldBeLessThanOrEqualTo(400);
    }
}
