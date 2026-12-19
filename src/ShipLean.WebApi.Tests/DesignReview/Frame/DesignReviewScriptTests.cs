using System.Text;
using ShipLean.WebApi.Features.DesignReview;

namespace ShipLean.WebApi.Tests.DesignReview.Frame;

[TestFixture]
public class DesignReviewScriptTests
{
    private static string Tag => Encoding.ASCII.GetString(DesignReviewScript.Tag());

    [Test]
    public void Tag_ShouldJoinTheThreeFilesInOrderInsideOneIife()
    {
        var bridge = Tag.IndexOf("const sl =", StringComparison.Ordinal);
        var choices = Tag.IndexOf("choice-form script", StringComparison.Ordinal);
        var annotate = Tag.IndexOf("in-page annotation script", StringComparison.Ordinal);

        (bridge >= 0 && bridge < choices && choices < annotate).ShouldBeTrue();
        Tag.ShouldStartWith("<script>(function () {");
        Tag.ShouldEndWith("})();</script>");
    }

    [Test]
    public void Tag_ShouldBeAsciiAndHoldNoOtherScriptEnd()
    {
        var bytes = DesignReviewScript.Tag().ToArray();

        bytes.All(b => b < 0x80).ShouldBeTrue();
        System.Text.RegularExpressions.Regex.Count(Tag, "</script", System.Text.RegularExpressions.RegexOptions.IgnoreCase).ShouldBe(1);
    }

    [Test]
    public void Tag_ShouldDefineSlWithSendAndOn()
    {
        Tag.ShouldContain("send: function (type, fields)");
        Tag.ShouldContain("on: function (type, handler)");
        Tag.ShouldContain("event.source !== parent");
    }
}
