using System.Text.RegularExpressions;

namespace ShipLean.Application.Features.DesignReview.Answers;

// The refs ("D4", "Q2") a design's HTML names with data-lavish-question, in page order, each once. A text scan of the stored HTML: no DOM is built, and what
// the page says is only a ref that the Feature then has to know. Anything else (a form's own name, "d4", "D", "D4x") is not a ref and is left out here.
public static partial class DesignAskScan
{
    public static IReadOnlyList<string> Refs(string html)
    {
        var refs = Attribute().Matches(Hidden().Replace(html, " "))
            .Select(match => match.Groups["v"].Value.Trim())
            .Where(value => RefShape().IsMatch(value))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return refs;
    }

    // Comments and the bodies of script and style hold no form the page shows.
    [GeneratedRegex(@"<!--.*?(?:-->|$)|<script\b.*?(?:</script\s*>|$)|<style\b.*?(?:</style\s*>|$)", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 2000)]
    private static partial Regex Hidden();

    [GeneratedRegex("""(?<![^\s"'/])data-lavish-question\s*=\s*(?:"(?<v>[^"]*)"|'(?<v>[^']*)'|(?<v>[^\s"'>=`]+))""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 2000)]
    private static partial Regex Attribute();

    [GeneratedRegex("^[DQ][1-9][0-9]{0,8}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 2000)]
    private static partial Regex RefShape();
}
