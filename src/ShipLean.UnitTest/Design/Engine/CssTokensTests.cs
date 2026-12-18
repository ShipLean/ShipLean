using ShipLean.Application.Features.Design;
using Shouldly;

namespace ShipLean.UnitTest.Design.Engine;

[TestFixture]
public class CssTokensTests
{
    [Test]
    public void Read_WhenPropertiesAreOnRoot_ShouldGiveThemInLight()
    {
        var tokens = CssTokens.Read(":root { --a: #fff; --b: 4px; } body { --c: red; }");

        tokens.Resolve("--a", false).ShouldBe("#fff");
        tokens.Resolve("--b", false).ShouldBe("4px");
        tokens.HasRootProperties.ShouldBeTrue();
        tokens.Has("--c").ShouldBeFalse();
    }

    [Test]
    public void Read_WhenRootIsInASelectorList_ShouldGiveThem()
    {
        var tokens = CssTokens.Read(":root, .theme-x { --a: #123456; }");

        tokens.Resolve("--a", false).ShouldBe("#123456");
    }

    [Test]
    public void Read_WhenThemeIsUsed_ShouldShowTheColoursAndFlagIt()
    {
        var tokens = CssTokens.Read("@theme { --color-a: #abcdef; }");

        tokens.UsesTheme.ShouldBeTrue();
        tokens.HasRootProperties.ShouldBeFalse();
        tokens.Resolve("--color-a", false).ShouldBe("#abcdef");
    }

    [Test]
    public void Read_WhenTailwindAndApplyAreUsed_ShouldFlagThem()
    {
        var tokens = CssTokens.Read("@tailwind base; .x { @apply p-4; } :root { --a: 1px; }");

        tokens.UsesTailwind.ShouldBeTrue();
        tokens.UsesApply.ShouldBeTrue();
        tokens.UsesTheme.ShouldBeFalse();
    }

    [Test]
    public void Read_WhenAPreprocessorVariableIsDeclared_ShouldFlagIt()
    {
        CssTokens.Read("$brand: #fff; :root { --a: 1px; }").UsesPreprocessorVariable.ShouldBeTrue();
        CssTokens.Read(":root { --a: 1px; }").UsesPreprocessorVariable.ShouldBeFalse();
    }

    [Test]
    public void Read_WhenDarkIsUnderTheMediaQueryAndForced_ShouldGiveTheDarkValues()
    {
        var tokens = CssTokens.Read("""
            :root { --a: #ffffff; --b: #111111; }
            @media (prefers-color-scheme: dark) { :root:not([data-theme="light"]) { --a: #000000; } }
            :root[data-theme="dark"] { --a: #000001; --b: #eeeeee; }
            """);

        tokens.Resolve("--a", false).ShouldBe("#ffffff");
        tokens.Resolve("--a", true).ShouldBe("#000001");
        tokens.Resolve("--b", true).ShouldBe("#eeeeee");
        tokens.HasDarkMedia.ShouldBeTrue();
        tokens.DarkMediaGuarded.ShouldBeTrue();
        tokens.DarkMediaNames.ShouldBe(["--a"]);
        tokens.DarkForcedNames.OrderBy(n => n).ShouldBe(["--a", "--b"]);
    }

    [Test]
    public void Read_WhenTheMediaQueryDoesNotGuardLight_ShouldSayItIsNotGuarded()
    {
        var tokens = CssTokens.Read("@media (prefers-color-scheme: dark) { :root { --a: #000; } }");

        tokens.HasDarkMedia.ShouldBeTrue();
        tokens.DarkMediaGuarded.ShouldBeFalse();
        tokens.Resolve("--a", true).ShouldBe("#000");
        tokens.Resolve("--a", false).ShouldBeNull();
    }

    [Test]
    public void Read_WhenLightIsForced_ShouldOverrideRoot()
    {
        var tokens = CssTokens.Read(":root { --a: #111; } :root[data-theme=\"light\"] { --a: #222; }");

        tokens.Resolve("--a", false).ShouldBe("#222");
    }

    [Test]
    public void Resolve_WhenAVarHasAFallback_ShouldUseItOnlyWhenTheNameIsMissing()
    {
        var tokens = CssTokens.Read(":root { --a: #111; --b: var(--a, #999); --c: var(--missing, #999); --d: var(--missing); }");

        tokens.Resolve("--b", false).ShouldBe("#111");
        tokens.Resolve("--c", false).ShouldBe("#999");
        tokens.Resolve("--d", false).ShouldBeNull();
    }

    [Test]
    public void Resolve_WhenAVarPointsAtTheOtherThemeValue_ShouldResolveInTheSameTheme()
    {
        var tokens = CssTokens.Read(":root { --a: #fff; --b: var(--a); } :root[data-theme=dark] { --a: #000; }");

        tokens.Resolve("--b", true).ShouldBe("#000");
        tokens.Resolve("--b", false).ShouldBe("#fff");
    }

    [Test]
    public void Resolve_WhenVarsAreACycle_ShouldGiveNothing()
    {
        var tokens = CssTokens.Read(":root { --a: var(--b); --b: var(--a); --c: var(--c); }");

        tokens.Resolve("--a", false).ShouldBeNull();
        tokens.Resolve("--c", false).ShouldBeNull();
    }

    [Test]
    public void Resolve_WhenTheChainIsTooDeep_ShouldGiveNothing()
    {
        var chain = string.Join(" ", Enumerable.Range(0, 40).Select(i => $"--v{i}: var(--v{i + 1});")) + " --v40: #fff;";
        var tokens = CssTokens.Read($":root {{ {chain} }}");

        tokens.Resolve("--v0", false).ShouldBeNull();
        tokens.Resolve("--v30", false).ShouldBe("#fff");
    }

    [Test]
    public void Read_WhenCommentsAndStringsHoldBracesAndSemicolons_ShouldNotBreakTheRules()
    {
        var tokens = CssTokens.Read("""
            /* :root { --ghost: #000; } */
            :root { --font: "a;b}c"; /* } */ --a: #fff; }
            """);

        tokens.Has("--ghost").ShouldBeFalse();
        tokens.Resolve("--font", false).ShouldBe("\"a;b}c\"");
        tokens.Resolve("--a", false).ShouldBe("#fff");
    }

    [Test]
    public void Read_WhenRulesAreNestedInAtRules_ShouldFindThem()
    {
        var tokens = CssTokens.Read("@layer base { :root { --a: #fff; } } @supports (display: grid) { @media (min-width: 1px) { :root { --b: #000; } } }");

        tokens.Resolve("--a", false).ShouldBe("#fff");
        tokens.Resolve("--b", false).ShouldBe("#000");
    }

    [TestCase("#fff", true)]
    [TestCase("rgb(1 2 3)", true)]
    [TestCase("0 1px 2px rgba(0, 0, 0, .1)", true)]
    [TestCase("var(--x)", false)]
    [TestCase("calc(1px + 2px)", false)]
    [TestCase("color-mix(in srgb, red, blue)", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void IsLiteral_WhenGivenAValue_ShouldSayIfItHoldsNoDependency(string? value, bool expected)
    {
        CssTokens.IsLiteral(value).ShouldBe(expected);
    }
}
