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
        Tag.ShouldNotContain("<!--");
    }

    [Test]
    public void Tag_WhenASourceFileHoldsNonAscii_ShouldCarryItAsUnicodeEscapesNotQuestionMarks()
    {
        // Checked on the source text: the bytes of an ASCII-encoded string are always below 0x80, whatever was lost on the way.
        var nonAscii = DesignReviewScript.Files.SelectMany(DesignReviewScript.Source).Where(c => c >= 0x80).Distinct().ToList();

        nonAscii.ShouldAllBe(c => Tag.Contains($"\\u{(int)c:x4}", StringComparison.Ordinal));
        DesignReviewScript.Files.ShouldAllBe(f => !DesignReviewScript.Source(f).Contains('?', StringComparison.Ordinal) || Tag.Contains('?', StringComparison.Ordinal));
    }

    [Test]
    public void Escape_WhenTextHoldsNonAscii_ShouldWriteEachCodeUnitAsAnEscape()
    {
        DesignReviewScript.Escape("a\u2026\u00d7b \U0001F600").ShouldBe("a\\u2026\\u00d7b \\ud83d\\ude00");
        DesignReviewScript.Escape("plain 'text'\n").ShouldBe("plain 'text'\n");
    }

    [Test]
    public void Tag_ShouldDefineSlWithSendAndOn()
    {
        Tag.ShouldContain("send: function (type, fields)");
        Tag.ShouldContain("on: function (type, handler)");
        Tag.ShouldContain("event.source !== parent");
    }
}
