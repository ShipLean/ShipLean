using System.Text;
using ShipLean.WebApi.Features.DesignReview;

namespace ShipLean.WebApi.Tests.DesignReview.Frame;

[TestFixture]
public class DesignFrameInjectionTests
{
    private static string Inject(string html) => Encoding.UTF8.GetString(DesignFrameInjection.Inject(Encoding.UTF8.GetBytes(html), Encoding.ASCII.GetBytes("<S>")));

    [Test]
    public void Inject_WhenBodyEnds_ShouldInsertBeforeIt()
    {
        Inject("<p>x</p></body></html>").ShouldBe("<p>x</p><S></body></html>");
    }

    [Test]
    public void Inject_WhenBodyEndIsUpperCase_ShouldStillInsertBeforeIt()
    {
        Inject("<p>x</P></BODY>").ShouldBe("<p>x</P><S></BODY>");
    }

    [Test]
    public void Inject_WhenBodyEndsTwice_ShouldUseTheLast()
    {
        Inject("<script>var s='</body>';</script></body>").ShouldBe("<script>var s='</body>';</script><S></body>");
    }

    [Test]
    public void Inject_WhenNoBody_ShouldAppend()
    {
        Inject("<p>héllo</p>").ShouldBe("<p>héllo</p><S>");
    }

    [Test]
    public void Inject_WhenBodyEndHasWhitespaceBeforeTheBracket_ShouldInsertBeforeIt()
    {
        Inject("<p>x</p></BoDy\n>").ShouldBe("<p>x</p><S></BoDy\n>");
    }

    [Test]
    public void Inject_WhenALaterBodyEndIsInAComment_ShouldSkipTheComment()
    {
        Inject("<p>x</p></body></html><!-- </body> -->").ShouldBe("<p>x</p><S></body></html><!-- </body> -->");
    }

    [Test]
    public void Inject_WhenAScriptStringHoldsBodyEndAndThePageHasNoRealOne_ShouldAppend()
    {
        Inject("<script>var s='</body>';</script><p>x</p>").ShouldBe("<script>var s='</body>';</script><p>x</p><S>");
    }

    [Test]
    public void Inject_WhenAScriptIsNeverClosedAndHoldsBodyEnd_ShouldAppend()
    {
        Inject("<p>x</p><SCRIPT>var s='</body>';").ShouldBe("<p>x</p><SCRIPT>var s='</body>';<S>");
    }

    [Test]
    public void Inject_WhenACustomElementStartsWithBody_ShouldNotTreatItAsTheBodyEnd()
    {
        Inject("<body-card>x</body-card>").ShouldBe("<body-card>x</body-card><S>");
    }

    [Test]
    public void Inject_WhenAScriptFollowsTheRealBodyEnd_ShouldStillUseTheRealOne()
    {
        Inject("<p>x</p></body><script>1</script>").ShouldBe("<p>x</p><S></body><script>1</script>");
    }

    [Test]
    public void Inject_WhenPageIsUtf16WithABom_ShouldServeItUnchanged()
    {
        var page = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("<p>x</p></body>")).ToArray();
        var bigEndian = Encoding.BigEndianUnicode.GetPreamble().Concat(Encoding.BigEndianUnicode.GetBytes("<p>x</p></body>")).ToArray();

        DesignFrameInjection.Inject(page, Encoding.ASCII.GetBytes("<S>")).ShouldBe(page);
        DesignFrameInjection.Inject(bigEndian, Encoding.ASCII.GetBytes("<S>")).ShouldBe(bigEndian);
    }
}
