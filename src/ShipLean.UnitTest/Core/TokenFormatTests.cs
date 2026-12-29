using System.Globalization;
using System.Text.Json;
using ShipLean.Core;
using ShipLean.TestSupport;

namespace ShipLean.UnitTest.Core;

[TestFixture]
public class TokenFormatTests
{
    private static readonly JsonElement Cases = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "estimates", "token-format-cases.json"))).RootElement;

    private static IEnumerable<TestCaseData> FormatCases()
        => Cases.GetProperty("format").EnumerateArray().Select(c => new TestCaseData(c[0].GetInt64(), c[1].GetString()));

    private static IEnumerable<TestCaseData> ParseCases()
        => Cases.GetProperty("parse").EnumerateArray().Select(c => new TestCaseData(
            c.GetProperty("text").GetString(),
            c.GetProperty("ok").GetBoolean(),
            c.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt64() : (long?)null));

    [TestCaseSource(nameof(FormatCases))]
    public void Format_WhenCaseFromSharedFile_ShouldWriteIt(long tokens, string expected)
    {
        TokenFormat.Format(tokens).ShouldBe(expected);
    }

    [TestCaseSource(nameof(ParseCases))]
    public void TryParse_WhenCaseFromSharedFile_ShouldReadOrRefuseIt(string text, bool ok, long? expected)
    {
        TokenFormat.TryParse(text, out var tokens).ShouldBe(ok);
        tokens.ShouldBe(expected);
    }

    [Test]
    public void TryParse_WhenNull_ShouldReadNotEstimated()
    {
        TokenFormat.TryParse(null, out var tokens).ShouldBeTrue();
        tokens.ShouldBeNull();
    }

    [Test]
    public void Format_WhenCultureWritesDecimalComma_ShouldStillWriteAPoint()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            TokenFormat.Format(1_250_000).ShouldBe("1.25m");
            TokenFormat.TryParse("1.25m", out var tokens).ShouldBeTrue();
            tokens.ShouldBe(1_250_000);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }
}
