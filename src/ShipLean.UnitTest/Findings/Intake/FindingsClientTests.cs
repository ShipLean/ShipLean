using ShipLean.Application.Features.Findings.Intake;

namespace ShipLean.UnitTest.Findings.Intake;

public class FindingsClientTests
{
    private const string Webkit = "AppleWebKit/537.36 (KHTML, like Gecko)";

    [TestCase($"Mozilla/5.0 (Windows NT 10.0; Win64; x64) {Webkit} Chrome/142.0 Safari/537.36 Edg/142.0", "Edge", "Windows", "desktop")]
    [TestCase($"Mozilla/5.0 (Windows NT 10.0; Win64; x64) {Webkit} Chrome/142.0 Safari/537.36 OPR/120.0", "Other", "Windows", "desktop")]
    [TestCase("Mozilla/5.0 (X11; Linux x86_64; rv:140.0) Gecko/20100101 Firefox/140.0", "Firefox", "Linux", "desktop")]
    [TestCase($"Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) {Webkit} Version/26.0 Safari/605.1.15", "Safari", "macOS", "desktop")]
    [TestCase($"Mozilla/5.0 (iPhone; CPU iPhone OS 26_0 like Mac OS X) {Webkit} Version/26.0 Mobile/15E148 Safari/604.1", "Safari", "iOS", "phone")]
    [TestCase($"Mozilla/5.0 (iPad; CPU OS 26_0 like Mac OS X) {Webkit} CriOS/142.0 Mobile/15E148 Safari/604.1", "Chrome", "iOS", "tablet")]
    [TestCase($"Mozilla/5.0 (Linux; Android 16; K) {Webkit} Chrome/142.0 Mobile Safari/537.36", "Chrome", "Android", "phone")]
    [TestCase($"Mozilla/5.0 (Linux; Android 16; K) {Webkit} Chrome/142.0 Safari/537.36", "Chrome", "Android", "tablet")]
    [TestCase("curl/8.0", "Other", "Other", "desktop")]
    public void From_WhenABrowserSendsItsUserAgent_ShouldKeepThreeWords(string userAgent, string browser, string os, string device)
    {
        FindingsClient.From(userAgent, null).ShouldBe(new FindingsClient(browser, os, device, null));
    }

    [TestCase("en", "en")]
    [TestCase("EN-au,en;q=0.9", "en-AU")]
    [TestCase("zh-hant;q=0.8", "zh-Hant")]
    [TestCase("zh-Hant-TW", "zh-Hant-TW")]
    [TestCase("es-419", "es-419")]
    [TestCase("*", null)]
    [TestCase("english", null)]
    [TestCase("en-AU-someone@example.com", null)]
    [TestCase("", null)]
    [TestCase(null, null)]
    public void From_WhenALanguageIsSent_ShouldKeepOnlyATag(string? header, string? language)
    {
        FindingsClient.From(null, header).ShouldBe(new FindingsClient(null, null, null, language));
    }
}
