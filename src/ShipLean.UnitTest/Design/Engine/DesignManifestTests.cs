using ShipLean.Application.Features.Design;
using Shouldly;

namespace ShipLean.UnitTest.Design.Engine;

[TestFixture]
public class DesignManifestTests
{
    private static readonly DesignEngine Engine = new();

    private const string Minimal = """{ "tokens": "design/tokens.css" }""";

    [Test]
    public void ParseManifest_WhenGivenTheAuroraManifest_ShouldReadItsParts()
    {
        var json = File.ReadAllText(Path.Combine(ShipLean.TestSupport.RepoPaths.Root, "src", "ShipLean.TestSupport", "TaskChanges", "repos", "acme", "aurora", "files", "main", "design", "design-system.json"));

        var manifest = Engine.ParseManifest(json).Manifest!;

        manifest.Name.ShouldBe("Aurora");
        manifest.Tier.ShouldBe(2);
        manifest.Tokens.ShouldBe("design/tokens.css");
        manifest.Roles["primary"].ShouldBe("--color-primary");
        manifest.Roles.Count.ShouldBe(15);
        manifest.Scales["type"].ShouldBe(["--text-xs", "--text-sm", "--text-base", "--text-lg"]);
        manifest.Scales["shadow"].Count.ShouldBe(2);
        manifest.Logo.Count.ShouldBe(6);
        manifest.Screens["web"].ShouldBe(["design/screens"]);
        manifest.OtherPaths.ShouldBeEmpty();
    }

    [Test]
    public void ParseManifest_WhenItHoldsComponentsAndAppThemes_ShouldListThemAsOtherPaths()
    {
        var json = """{ "tokens": "a.css", "components": { "gallery": "g.html", "inventory": "c.md" }, "app": { "web": { "theme": "src/index.css" }, "mobile": {} } }""";

        Engine.ParseManifest(json).Manifest!.OtherPaths.ShouldBe(["g.html", "c.md", "src/index.css"]);
    }

    [Test]
    public void ParseManifest_WhenFoldersEndInASlash_ShouldHoldThePlainPaths()
    {
        var json = """{ "tokens": "a.css", "screens": { "web": ["design/screens/"], "app": ["ok"] }, "components": { "gallery": "docs/" }, "app": { "web": { "theme": "src/styles/" } } }""";

        var manifest = Engine.ParseManifest(json).Manifest!;

        manifest.Screens["web"].ShouldBe(["design/screens"]);
        manifest.Screens["app"].ShouldBe(["ok"]);
        manifest.OtherPaths.ShouldBe(["docs", "src/styles"]);
    }

    [TestCase("""{ "tokens": "a.css", "screens": { "web": ["/"] } }""", "/")]
    [TestCase("""{ "tokens": "a.css", "screens": { "web": ["//"] } }""", "//")]
    [TestCase("""{ "tokens": "a.css", "screens": { "web": ["a//"] } }""", "a//")]
    [TestCase("""{ "tokens": "a.css", "screens": { "web": ["../x/"] } }""", "../x/")]
    [TestCase("""{ "tokens": "a.css", "screens": { "web": ["/a/"] } }""", "/a/")]
    [TestCase("""{ "tokens": "a.css", "components": { "gallery": "../x/" } }""", "../x/")]
    [TestCase("""{ "tokens": "a.css", "app": { "web": { "theme": "a//" } } }""", "a//")]
    public void ParseManifest_WhenAFolderOrFileSlashIsNotAllowed_ShouldRefuseIt(string json, string path)
    {
        Engine.ParseManifest(json).Problem.ShouldBe($"names a path outside the repository: {path}");
    }

    [Test]
    public void ParseManifest_WhenItHasUnknownKeys_ShouldAcceptThem()
    {
        var json = """{ "tokens": "a.css", "themes": { "default": "system" }, "fonts": ["x"], "ci": { "4.1": "job" }, "extra": 5, "logo": { "other": "x.png" } }""";

        var result = Engine.ParseManifest(json);

        result.Problem.ShouldBeNull();
        result.Manifest!.Logo.ShouldBeEmpty();
    }

    [Test]
    public void ParseManifest_WhenTheJsonIsBroken_ShouldNameTheLine()
    {
        var result = Engine.ParseManifest("{\n  \"tokens\": \"a.css\",\n  oops\n}");

        result.Manifest.ShouldBeNull();
        result.Problem.ShouldBe("has a JSON error on line 3");
    }

    [Test]
    public void ParseManifest_WhenTheJsonHasAComment_ShouldCallItAJsonError()
    {
        Engine.ParseManifest("// note\n{}").Problem.ShouldBe("has a JSON error on line 1");
    }

    [Test]
    public void ParseManifest_WhenGivenNothing_ShouldNotThrow()
    {
        Engine.ParseManifest(string.Empty).Problem.ShouldBe("has a JSON error on line 1");
    }

    [TestCase("[]")]
    [TestCase("\"text\"")]
    [TestCase("7")]
    public void ParseManifest_WhenItIsNotAnObject_ShouldSaySo(string json)
    {
        Engine.ParseManifest(json).Problem.ShouldBe("isn’t a JSON object");
    }

    [TestCase("{}")]
    [TestCase("""{ "tokens": "" }""")]
    public void ParseManifest_WhenItNamesNoTokensFile_ShouldSaySo(string json)
    {
        Engine.ParseManifest(json).Problem.ShouldBe("names no tokens file");
    }

    [TestCase("""{ "tokens": 5 }""", "has a tokens that isn’t a string")]
    [TestCase("""{ "tokens": "a.css", "tier": "two" }""", "has a tier that isn’t a number")]
    [TestCase("""{ "tokens": "a.css", "roles": [] }""", "has a roles that isn’t an object")]
    [TestCase("""{ "tokens": "a.css", "roles": { "primary": 1 } }""", "has a roles.primary that isn’t a string")]
    [TestCase("""{ "tokens": "a.css", "scales": { "type": "x" } }""", "has a scales.type that isn’t a list")]
    [TestCase("""{ "tokens": "a.css", "scales": { "type": [1] } }""", "has a scales.type that isn’t a list of strings")]
    [TestCase("""{ "tokens": "a.css", "screens": { "web": {} } }""", "has a screens.web that isn’t a list")]
    [TestCase("""{ "tokens": "a.css", "app": { "web": { "theme": 3 } } }""", "has a app.web.theme that isn’t a string")]
    public void ParseManifest_WhenAKeyHasTheWrongType_ShouldNameTheKey(string json, string problem)
    {
        Engine.ParseManifest(json).Problem.ShouldBe(problem);
    }

    [TestCase("""{ "tokens": "../tokens.css" }""", "../tokens.css")]
    [TestCase("""{ "tokens": "/etc/tokens.css" }""", "/etc/tokens.css")]
    [TestCase("""{ "tokens": "a.css", "logo": { "mark": "a\\b.svg" } }""", "a\\b.svg")]
    [TestCase("""{ "tokens": "a.css", "screens": { "web": ["ok", "x/../y"] } }""", "x/../y")]
    [TestCase("""{ "tokens": "a.css", "components": { "gallery": "./g.html" } }""", "./g.html")]
    [TestCase("""{ "tokens": "a.css", "app": { "web": { "theme": "a//b.css" } } }""", "a//b.css")]
    public void ParseManifest_WhenAPathLeavesTheRepository_ShouldNameIt(string json, string path)
    {
        Engine.ParseManifest(json).Problem.ShouldBe($"names a path outside the repository: {path}");
    }

    [Test]
    public void ParseManifest_WhenTokensIsNotCss_ShouldSaySo()
    {
        Engine.ParseManifest("""{ "tokens": "design/tokens.json" }""").Problem.ShouldBe("has a tokens that isn’t a .css file");
    }

    [Test]
    public void ParseManifest_WhenALogoIsNotSvg_ShouldNameTheKey()
    {
        Engine.ParseManifest("""{ "tokens": "a.css", "logo": { "mark": "mark.png" } }""").Problem.ShouldBe("has a logo.mark that isn’t a .svg file");
    }

    [TestCase("""{ "tokens": "a.css", "tier": 9 }""", 4)]
    [TestCase("""{ "tokens": "a.css", "tier": -3 }""", 0)]
    [TestCase("""{ "tokens": "a.css", "tier": 2.9 }""", 2)]
    [TestCase("""{ "tokens": "a.css" }""", 0)]
    public void ParseManifest_WhenTierIsOutsideTheRange_ShouldClampIt(string json, int tier)
    {
        Engine.ParseManifest(json).Manifest!.Tier.ShouldBe(tier);
    }

    [Test]
    public void ParseManifest_WhenItHasNoName_ShouldUseTheDefaultName()
    {
        Engine.ParseManifest(Minimal).Manifest!.Name.ShouldBe("Design system");
    }
}
