using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Identity;
using ShipLean.Contracts;
using ShipLean.Contracts.Attachments;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.AcceptanceTests.Lanes.DesignReview;

// annotate.js in the real served frame: the frame URL is opened top-level, where the page is its own parent, so what the script posts to `parent`
// comes back to the page and is recorded; messages the panel would send are posted the same way. The listener is installed before any page script runs.
[TestFixture]
public class AnnotateScriptTests : DesignReviewSeededTest
{
    private const string Name = "annotate.html";
    private const string Listener = "window.__msgs = []; window.addEventListener('message', e => { if (e.data && e.data.sl === 1) window.__msgs.push(e.data); });";

    private static readonly string Design =
        "<!doctype html><html><body style=\"margin:0;font:16px sans-serif\">" +
        "<div id=\"opt-card\" data-testid=\"card\" data-name=\"Option card\" style=\"margin:40px;padding:20px;width:300px;border:1px solid #888\">Finish setting up card</div>" +
        "<p data-testid=\"para\" style=\"margin:40px\">Pick this exact sentence of words to quote.</p>" +
        "<form style=\"margin:40px\" onsubmit=\"return false\"><input type=\"radio\" name=\"r\" data-testid=\"radio\"> <a href=\"#top\" data-testid=\"link\">a link</a> " +
        "<button type=\"submit\" data-testid=\"submit\">Send</button></form>" +
        "<section id=\"long\" data-testid=\"long\" style=\"margin:40px\">" + new string('x', 3000) + "</section>" +
        "<div style=\"height:2000px\"></div></body></html>";

    // The acceptance host starts with no test user, so Host.ActAs has nothing to drive; registering ActingCurrentUser the way TestAuthentication does
    // lets the store write as Joel from Host.Services (requests still use the real request user). The base keeps the blob store in memory.
    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices?.Invoke(services);
        services.AddSingleton<ActingCurrentUser>(sp => new ActingCurrentUser(sp, new CurrentUser(sp.GetRequiredService<ICurrentRequest>())));
        services.AddSingleton<ICurrentUser>(sp => sp.GetRequiredService<ActingCurrentUser>());
    };

    [OneTimeSetUp]
    public async Task AddTestDesign()
    {
        Host.ActAs(SeedIds.Users.Joel);
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAttachmentStore>()
            .AddAsync(SeedIds.DesignReview.Feature, Name, "text/html", new MemoryStream(Encoding.UTF8.GetBytes(Design)), design: true);
    }

    [Test]
    public async Task Click_WhenOnAPart_ShouldSendPickedWithItsSelectorAndRect()
    {
        await OpenAsync();
        var card = Page.GetByTestId("card");
        var box = (await card.BoundingBoxAsync())!;

        await card.ClickAsync();

        var picked = await WaitForAsync("m.type === 'picked'");
        var anchor = picked.GetProperty("anchor");
        anchor.GetProperty("selector").GetString().ShouldBe("div#opt-card");
        anchor.GetProperty("name").GetString().ShouldBe("Option card");
        anchor.GetProperty("textStart").ValueKind.ShouldBe(JsonValueKind.Null);
        anchor.GetProperty("quote").GetString().ShouldBe("Finish setting up card");
        anchor.GetProperty("snippet").GetString().ShouldStartWith("<div id=\"opt-card\"");
        picked.GetProperty("rect").GetProperty("x").GetDouble().ShouldBe(box.X, 1);
        picked.GetProperty("rect").GetProperty("w").GetDouble().ShouldBe(box.Width, 1);
    }

    [Test]
    public async Task Click_WhenOnAControl_ShouldNotPick()
    {
        await OpenAsync();

        await Page.GetByTestId("radio").ClickAsync();
        await Page.GetByTestId("link").ClickAsync();
        await Page.GetByTestId("submit").ClickAsync();
        await Page.GetByTestId("card").ClickAsync();

        // The last click is a part: it is the only pick, so the controls before it sent none.
        await WaitForAsync("m.type === 'picked'");
        (await Page.EvaluateAsync<int>("() => window.__msgs.filter(m => m.type === 'picked').length")).ShouldBe(1);
    }

    [Test]
    public async Task Select_WhenText_ShouldSendTheRangeAndQuote()
    {
        await OpenAsync();

        await Page.GetByTestId("para").ClickAsync(new LocatorClickOptions { ClickCount = 3 });

        var picked = await WaitForAsync("m.type === 'picked' && m.anchor.textStart !== null");
        var anchor = picked.GetProperty("anchor");
        anchor.GetProperty("selector").GetString().ShouldBe("html > body > p");
        anchor.GetProperty("quote").GetString().ShouldBe("Pick this exact sentence of words to quote.");
        anchor.GetProperty("textStart").GetInt32().ShouldBe(0);
        anchor.GetProperty("textEnd").GetInt32().ShouldBe("Pick this exact sentence of words to quote.".Length);
    }

    [Test]
    public async Task Pins_WhenAnAnchorIsGone_ShouldReportItMissing()
    {
        await OpenAsync();

        await SendPinsAsync();

        var report = await WaitForAsync("m.type === 'pins' && Array.isArray(m.found)");
        report.GetProperty("found").EnumerateArray().Select(x => x.GetString()).ShouldBe(["here"]);
        report.GetProperty("missing").EnumerateArray().Select(x => x.GetString()).ShouldBe(["gone"]);
    }

    [Test]
    public async Task Pins_ShouldBeOutsideThePagesDom()
    {
        await OpenAsync();
        var before = await Page.EvaluateAsync<string>("() => document.body.innerHTML");

        await SendPinsAsync();
        await WaitForAsync("m.type === 'pins' && Array.isArray(m.found)");

        (await Page.EvaluateAsync<string>("() => document.body.innerHTML")).ShouldBe(before);
        (await Page.EvaluateAsync<int>("() => document.querySelectorAll('.pin').length")).ShouldBe(0);
        // The overlay's host is outside <body> and its shadow root is closed, so the page's own scripts can't reach the pins.
        (await Page.EvaluateAsync<string>("() => document.documentElement.querySelectorAll('[data-sl-annotate]').length + ':' + document.body.querySelectorAll('[data-sl-annotate]').length + ':' + document.querySelector('[data-sl-annotate]').shadowRoot"))
            .ShouldBe("1:0:null");
    }

    [Test]
    public async Task Track_WhenScrolled_ShouldReportTheNewRect()
    {
        await OpenAsync();
        await Page.EvaluateAsync("() => window.postMessage({ sl: 1, type: 'track', key: 'k', anchor: " + CardAnchor + " }, '*')");
        var first = await WaitForAsync("m.type === 'rect' && m.key === 'k' && m.rect !== null");
        var y = first.GetProperty("rect").GetProperty("y").GetDouble();

        await Page.EvaluateAsync("() => window.scrollBy(0, 30)");

        var moved = await WaitForAsync("m.type === 'rect' && m.key === 'k' && m.rect !== null && m.rect.y < " + y.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " - 20");
        moved.GetProperty("rect").GetProperty("y").GetDouble().ShouldBe(y - 30, 1);
        moved.GetProperty("vh").GetDouble().ShouldBeGreaterThan(0);
    }

    [Test]
    public async Task Picked_WhenTheSnippetIsLong_ShouldCutItToTheLimit()
    {
        await OpenAsync();

        await Page.GetByTestId("long").ClickAsync();

        var anchor = (await WaitForAsync("m.type === 'picked'")).GetProperty("anchor");
        anchor.GetProperty("snippet").GetString()!.Length.ShouldBe(2000);
        anchor.GetProperty("quote").GetString()!.Length.ShouldBe(500);
    }

    private const string CardAnchor = "{ selector: '#opt-card', name: 'Option card', textStart: null, textEnd: null, quote: 'Finish setting up card', snippet: '' }";

    private Task SendPinsAsync() => Page.EvaluateAsync(
        "() => window.postMessage({ sl: 1, type: 'pins', pins: [" +
        "{ id: 'here', n: 1, on: false, anchor: " + CardAnchor + " }," +
        "{ id: 'gone', n: 2, on: false, anchor: { selector: '#not-in-this-version', name: null, textStart: null, textEnd: null, quote: 'x', snippet: '' } }] }, '*')");

    private async Task OpenAsync()
    {
        var minted = await Page.APIRequest.PostAsync(
            $"/api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104/frame?name={Name}&reopen=true",
            new APIRequestContextOptions { Headers = new Dictionary<string, string> { ["X-ShipLean-Client"] = "design-review-annotate-test" } });
        minted.Ok.ShouldBeTrue(await minted.TextAsync());
        var baseUrl = JsonDocument.Parse(await minted.TextAsync()).RootElement.GetProperty("baseUrl").GetString();
        await Page.AddInitScriptAsync(Listener);
        await Page.GotoAsync(baseUrl + Name);
        await WaitForAsync("m.type === 'ready'");
    }

    // The first recorded message the predicate (over `m`) accepts.
    private async Task<JsonElement> WaitForAsync(string predicate)
    {
        var handle = await Page.WaitForFunctionAsync($"() => window.__msgs.find(m => {predicate})");
        return await handle.JsonValueAsync<JsonElement>();
    }
}
