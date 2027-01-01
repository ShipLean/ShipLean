using ShipLean.WebApi;

namespace ShipLean.UnitTest.Mcp;

[TestFixture]
public class FindingsGuideResourceTests
{
    [Test]
    public void FindingsGuide_WhenBuilt_ShouldFindItsEmbeddedText()
    {
        using var stream = typeof(ApiMarker).Assembly.GetManifestResourceStream("findings-guide/index.md").ShouldNotBeNull();
        using var reader = new StreamReader(stream);

        var text = reader.ReadToEnd();

        text.ShouldContain("`setup`");
        text.ShouldContain("`web`");
        text.ShouldContain("`mcp`");
    }
}
