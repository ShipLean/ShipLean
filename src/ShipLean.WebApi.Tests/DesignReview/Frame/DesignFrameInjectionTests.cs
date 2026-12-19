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
}
