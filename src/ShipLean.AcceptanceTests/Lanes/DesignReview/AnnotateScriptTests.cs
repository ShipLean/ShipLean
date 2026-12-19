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
    // Top-level the page is its own parent, so what the frame posts to `parent` comes back to its own handlers (a pins report would reset its pins
    // and be sent again, without end). The recorder is first, both are capture listeners, and the second stops the frame-to-parent shapes only.
    private const string Listener =
        "window.__msgs = []; window.addEventListener('message', e => { if (e.data && e.data.sl === 1) window.__msgs.push(e.data); }, true);" +
        "window.addEventListener('message', e => { if (e.data && e.data.sl === 1 && ('found' in e.data || e.data.type === 'pin')) e.stopImmediatePropagation(); }, true);";

    private static readonly string Design =
        "<!doctype html><html><body style=\"margin:0;font:16px sans-serif\">" +
        "<div id=\"opt-card\" data-testid=\"card\" data-name=\"Option card\" style=\"margin:40px;padding:20px;width:300px;border:1px solid #888\">Finish setting up <span data-testid=\"card-child\">card</span></div>" +
        "<form id=\"q-form\" data-lavish-question=\"D4\" onsubmit=\"return false\" style=\"margin:40px\"><div id=\"opt-b\" data-name=\"Option B card\" style=\"padding:10px;width:240px;border:1px solid #888\">" +
        "<h3 data-testid=\"opt-heading\" style=\"margin:0\">Only in Settings</h3><svg data-testid=\"opt-image\" width=\"60\" height=\"30\"><rect width=\"60\" height=\"30\" fill=\"#ccc\"/></svg>" +
        "<label data-testid=\"opt-label\"><input type=\"radio\" name=\"D4\" value=\"b\" data-testid=\"opt-radio\"> B</label></div></form>" +
        "<p data-testid=\"para\" style=\"margin:40px\">Pick this exact sentence of words to quote.</p>" +
        "<form style=\"margin:40px\" onsubmit=\"return false\"><input type=\"radio\" name=\"r\" data-testid=\"radio\"> <a href=\"#top\" data-testid=\"link\">a link</a> " +
        "<button type=\"submit\" data-testid=\"submit\">Send</button></form>" +
        "<svg width=\"200\" height=\"60\" style=\"margin:40px\"><g id=\"node-a\"><rect data-testid=\"node\" x=\"0\" y=\"0\" width=\"100\" height=\"40\" fill=\"#ccc\"/></g><rect data-testid=\"bare\" x=\"110\" y=\"0\" width=\"60\" height=\"40\" fill=\"#999\"/></svg>" +
        "<div role=\"tab\" data-testid=\"tab\" onclick=\"window.tabRan = 1\" style=\"margin:40px;width:100px\">Tab</div>" +
        "<p id=\"edit\" style=\"margin:40px\">beta gamma delta</p>" +
        "<div id=\"redraw\" style=\"margin:40px\"><span id=\"inner\">Drawn part</span></div>" +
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

        await card.ClickAsync(new LocatorClickOptions { Position = new Position { X = 5, Y = 5 } });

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
    public async Task Click_WhenOnTheNonControlPartOfAnOptionCardInAQuestionForm_ShouldPickThatCard()
    {
        await OpenAsync();

        await Page.GetByTestId("opt-heading").ClickAsync();

        var picked = await WaitForAsync("m.type === 'picked'");
        picked.GetProperty("anchor").GetProperty("selector").GetString().ShouldBe("div#opt-b > h3");
        picked.GetProperty("anchor").GetProperty("name").GetString().ShouldBe("Option B card");
    }

    [Test]
    public async Task Click_WhenOnAnOptionCardsImageInAQuestionForm_ShouldPickIt()
    {
        await OpenAsync();

        await Page.GetByTestId("opt-image").ClickAsync();

        var picked = await WaitForAsync("m.type === 'picked'");
        picked.GetProperty("anchor").GetProperty("name").GetString().ShouldBe("Option B card");
    }

    [Test]
    public async Task Click_WhenOnAnOptionCardsRadioOrLabel_ShouldSelectItAndNotPick()
    {
        await OpenAsync();

        await Page.GetByTestId("opt-label").ClickAsync();
        (await Page.GetByTestId("opt-radio").IsCheckedAsync()).ShouldBeTrue();
        await Page.GetByTestId("opt-radio").ClickAsync();
        await Page.GetByTestId("card").ClickAsync();

        // The card click is the only pick: the label and the radio sent none.
        await WaitForAsync("m.type === 'picked'");
        (await Page.EvaluateAsync<int>("() => window.__msgs.filter(m => m.type === 'picked').length")).ShouldBe(1);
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
    public async Task Click_WhenOnADiagramNodeWithAnId_ShouldPickTheNode()
    {
        await OpenAsync();

        await Page.GetByTestId("node").ClickAsync();

        var anchor = (await WaitForAsync("m.type === 'picked'")).GetProperty("anchor");
        anchor.GetProperty("selector").GetString().ShouldBe("g#node-a");
        anchor.GetProperty("name").GetString().ShouldBe("node-a");
    }

    [Test]
    public async Task Click_WhenOnADiagramPartWithNoId_ShouldPickTheSvg()
    {
        await OpenAsync();

        await Page.GetByTestId("bare").ClickAsync();

        (await WaitForAsync("m.type === 'picked'")).GetProperty("anchor").GetProperty("snippet").GetString().ShouldStartWith("<svg");
    }

    [Test]
    public async Task Click_WhenOnAnAriaWidget_ShouldRunThePagesHandlerAndNotPick()
    {
        await OpenAsync();

        await Page.GetByTestId("tab").ClickAsync();
        await Page.GetByTestId("card").ClickAsync();

        await WaitForAsync("m.type === 'picked'");
        (await Page.EvaluateAsync<int>("() => window.tabRan")).ShouldBe(1);
        (await Page.EvaluateAsync<int>("() => window.__msgs.filter(m => m.type === 'picked').length")).ShouldBe(1);
    }

    [Test]
    public async Task Click_WhenOnAnUnnamedChild_ShouldNameItAfterTheNearestAncestor()
    {
        await OpenAsync();

        await Page.GetByTestId("card-child").ClickAsync();

        (await WaitForAsync("m.type === 'picked'")).GetProperty("anchor").GetProperty("name").GetString().ShouldBe("Option card");
    }

    [Test]
    public async Task Click_WhenUntrusted_ShouldNotPick()
    {
        await OpenAsync();

        await Page.EvaluateAsync("() => document.querySelector('[data-testid=card]').click()");
        await Page.GetByTestId("long").ClickAsync();

        await WaitForAsync("m.type === 'picked'");
        (await Page.EvaluateAsync<int>("() => window.__msgs.filter(m => m.type === 'picked').length")).ShouldBe(1);
        (await Page.EvaluateAsync<string>("() => window.__msgs.find(m => m.type === 'picked').anchor.selector")).ShouldBe("section#long");
    }

    [Test]
    public async Task Select_WhenTheSameSelectionIsClickedAgain_ShouldNotSendItTwice()
    {
        await OpenAsync();
        var para = Page.GetByTestId("para");

        await para.ClickAsync(new LocatorClickOptions { ClickCount = 3 });
        await WaitForAsync("m.type === 'picked' && m.anchor.textStart !== null");
        await Page.Mouse.UpAsync(); // a further mouseup over the same text, with the selection still live
        await Page.GetByTestId("long").ClickAsync(); // a marker after the repeat

        await WaitForAsync("m.type === 'picked' && m.anchor.textStart === null");
        (await Page.EvaluateAsync<int>("() => window.__msgs.filter(m => m.type === 'picked' && m.anchor.textStart !== null).length")).ShouldBe(1);
    }

    [Test]
    public async Task Select_WhenText_ShouldSendTheRangeAndQuote()
    {
        await OpenAsync();

        await Page.GetByTestId("para").ClickAsync(new LocatorClickOptions { ClickCount = 3 });

        var picked = await WaitForAsync("m.type === 'picked' && m.anchor.textStart !== null");
        var anchor = picked.GetProperty("anchor");
        anchor.GetProperty("selector").GetString().ShouldBe("html > body > p:nth-of-type(1)");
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
    public async Task Pins_ShouldBeDrawnAtThePartsTopRightAndClickable()
    {
        await OpenAsync();
        var box = (await Page.GetByTestId("card").BoundingBoxAsync())!;

        await SendPinsAsync();
        await WaitForAsync("m.type === 'pins' && Array.isArray(m.found)");

        var x = box.X + box.Width;
        var y = box.Y;
        (await Page.EvaluateAsync<bool>($"() => document.elementFromPoint({x.ToString(System.Globalization.CultureInfo.InvariantCulture)}, {y.ToString(System.Globalization.CultureInfo.InvariantCulture)}).hasAttribute('data-sl-annotate')")).ShouldBeTrue();
        await Page.Mouse.ClickAsync(x, y);

        var pin = await WaitForAsync("m.type === 'pin'");
        pin.GetProperty("id").GetString().ShouldBe("here");
        (await Page.EvaluateAsync<int>("() => window.__msgs.filter(m => m.type === 'picked').length")).ShouldBe(0);
    }

    [Test]
    public async Task Pins_WhenWordsAreAddedBeforeAQuote_ShouldKeepTheTextCommentFound()
    {
        await OpenAsync();
        await Page.EvaluateAsync("() => { document.getElementById('edit').textContent = 'New words. beta gamma delta'; }");

        await SendTextPinAsync("gamma");

        var report = await WaitForAsync("m.type === 'pins' && Array.isArray(m.found)");
        report.GetProperty("found").EnumerateArray().Select(x => x.GetString()).ShouldBe(["t"]);
    }

    [Test]
    public async Task Pins_WhenTheQuoteMovedAndOccursTwice_ShouldTakeTheMatchNearestTheOldOffset()
    {
        await OpenAsync();
        await Page.EvaluateAsync("() => { document.getElementById('edit').textContent = 'gamma one two gamma three'; }");

        await Page.EvaluateAsync(
            "() => window.postMessage({ sl: 1, type: 'track', key: 'k', anchor: { selector: '#edit', name: null, textStart: 13, textEnd: 18, quote: 'gamma', snippet: '' } }, '*')");

        var rect = (await WaitForAsync("m.type === 'rect' && m.rect")).GetProperty("rect");
        var second = await Page.EvaluateAsync<double>(
            "() => { const t = document.getElementById('edit').firstChild; const r = document.createRange(); r.setStart(t, 14); r.setEnd(t, 19); return r.getBoundingClientRect().left; }");
        rect.GetProperty("x").GetDouble().ShouldBe(second, 0.5);
    }

    [Test]
    public async Task Pins_WhenTheQuoteSurvivesOnlyInAScript_ShouldReportItMissing()
    {
        await OpenAsync();
        await Page.EvaluateAsync("() => { document.getElementById('edit').innerHTML = '<script type=\"text/plain\">gamma</script><style>.x{}</style>beta delta'; }");

        await SendTextPinAsync("gamma");

        var report = await WaitForAsync("m.type === 'pins' && Array.isArray(m.found)");
        report.GetProperty("missing").EnumerateArray().Select(x => x.GetString()).ShouldBe(["t"]);
    }

    [Test]
    public async Task Pins_WhenThePageUpdatesOftenAndAPinIsPressedSlowly_ShouldStillClick()
    {
        await OpenAsync();
        await Page.EvaluateAsync(
            "() => { const c = document.createElement('div'); c.id = 'clock'; document.body.appendChild(c); let n = 0; setInterval(() => { c.textContent = String(n++); }, 50); }");
        var box = (await Page.GetByTestId("card").BoundingBoxAsync())!;
        await SendPinsAsync();
        await WaitForAsync("m.type === 'pins' && Array.isArray(m.found)");
        await Page.WaitForTimeoutAsync(300);

        await Page.Mouse.MoveAsync(box.X + box.Width, box.Y);
        for (var i = 0; i < 6; i++)
        {
            await Page.Mouse.DownAsync();
            await Page.WaitForTimeoutAsync(150);
            await Page.Mouse.UpAsync();
            await Page.WaitForTimeoutAsync(37);
        }

        (await Page.EvaluateAsync<int>("() => window.__msgs.filter(m => m.type === 'pin' && m.id === 'here').length")).ShouldBe(6);
    }

    [Test]
    public async Task Pins_WhenTheQuoteIsGoneFromTheElement_ShouldReportTheTextCommentMissing()
    {
        await OpenAsync();
        await Page.EvaluateAsync("() => { document.getElementById('edit').textContent = 'beta delta'; }");

        await SendTextPinAsync("gamma");

        var report = await WaitForAsync("m.type === 'pins' && Array.isArray(m.found)");
        report.GetProperty("missing").EnumerateArray().Select(x => x.GetString()).ShouldBe(["t"]);
    }

    [Test]
    public async Task Pins_WhenAnElementsTextChanged_ShouldKeepItFound()
    {
        await OpenAsync();
        await Page.EvaluateAsync("() => { document.getElementById('opt-card').textContent = 'Renamed card'; }");

        await SendPinsAsync();

        var report = await WaitForAsync("m.type === 'pins' && Array.isArray(m.found)");
        report.GetProperty("found").EnumerateArray().Select(x => x.GetString()).ShouldBe(["here"]);
    }

    [Test]
    public async Task Pins_WhenThePageRedrawsTheAnchoredPart_ShouldReportAgain()
    {
        await OpenAsync();
        await Page.EvaluateAsync("() => window.postMessage({ sl: 1, type: 'pins', pins: [{ id: 'r', n: 1, on: false, anchor: { selector: '#inner', name: null, textStart: null, textEnd: null, quote: '', snippet: '' } }] }, '*')");
        var first = await WaitForAsync("m.type === 'pins' && Array.isArray(m.found)");
        first.GetProperty("found").EnumerateArray().Select(x => x.GetString()).ShouldBe(["r"]);
        await Page.EvaluateAsync("() => { window.__msgs.length = 0; document.getElementById('redraw').innerHTML = ''; }");

        var gone = await WaitForAsync("m.type === 'pins' && m.missing.includes('r')");
        gone.GetProperty("found").GetArrayLength().ShouldBe(0);
        await Page.EvaluateAsync("() => { window.__msgs.length = 0; document.getElementById('redraw').innerHTML = '<span id=\"inner\">Drawn again</span>'; }");

        var back = await WaitForAsync("m.type === 'pins' && m.found.includes('r')");
        back.GetProperty("missing").GetArrayLength().ShouldBe(0);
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

    private Task SendTextPinAsync(string quote) => Page.EvaluateAsync(
        "() => window.postMessage({ sl: 1, type: 'pins', pins: [{ id: 't', n: 1, on: false, anchor: { selector: '#edit', name: null, textStart: 6, textEnd: 11, quote: '" + quote + "', snippet: '' } }] }, '*')");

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
