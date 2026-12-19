using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.Application.Identity;
using ShipLean.Contracts;
using ShipLean.Contracts.Attachments;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.AcceptanceTests.Lanes.DesignReview;

// choices.js in the served review frame, at the C2 seam: the frame is opened top-level, so the page is its own parent and the `choice` messages it
// sends come back to a listener installed before any page script runs. The panel (lane B3) is not involved.
[TestFixture]
public class ChoiceFormTests : DesignReviewSeededTest
{
    private const string DesignName = "choices.html";

    private const string Listener = "window.__choices = []; window.__marker = 'same page'; window.addEventListener('message', e => { if (e.data && e.data.sl === 1 && e.data.type === 'choice') window.__choices.push(e.data); });";

    private const string Html = """
        <!doctype html><html><body>
        <form data-testid="plain" data-lavish-question="D4">
          <label><input type="radio" name="D4" value="recommended" data-testid="plain-a"> A. A card on Recordings</label>
          <label><input type="radio" name="D4" value="alternative:1" data-testid="plain-b"> B. Only in Settings</label>
          <button type="submit" data-testid="plain-submit">Queue answer D4</button>
        </form>
        <form data-testid="scripted" data-lavish-question="D5" onsubmit="window.lavish.queuePrompt('D5: Welcome', { text: 'Welcome', data: { question: 'D5', answer: 'recommended' } })">
          <label><input type="radio" name="D5" value="recommended" checked> Welcome</label>
          <button type="submit" data-testid="scripted-submit">Queue answer D5</button>
        </form>
        <form data-testid="elsewhere" data-lavish-question="Q2" action="https://example.invalid/post" method="post">
          <input type="text" name="t" value="Only the owner" data-testid="elsewhere-text">
          <button type="submit" data-testid="elsewhere-submit">Use this answer</button>
        </form>
        <form data-testid="locked" data-lavish-question="D9">
          <label><input type="radio" name="D9" value="a" data-testid="locked-a"> Offered</label>
          <label><input type="radio" name="D9" value="b" disabled data-testid="locked-b"> Not offered</label>
          <button type="submit">Queue answer D9</button>
        </form>
        <div data-lavish-question="D7" data-testid="wrapper"><form data-testid="wrapper-form"><button type="button" data-testid="wrapper-queue"
          onclick="window.lavish.queuePrompt('D7: x', { element: this, queueKey: 'D7', text: 'Wrapped', data: { answer: 'w' } }); window.lavish.sendQueuedPrompts();">Queue</button></form></div>
        <form data-testid="button-queue" data-lavish-question="D10">
          <label><input type="radio" name="D10" value="a" checked> One</label>
          <button type="submit" data-testid="button-queue-submit" onclick="window.lavish.queuePrompt('D10', { text: 'One', data: { question: 'D10', answer: 'a' } })">Queue answer D10</button>
        </form>
        <form data-testid="listened" data-lavish-question="D11">
          <label><input type="radio" name="D11" value="a" checked> One</label>
          <button type="submit" data-testid="listened-submit">Queue answer D11</button>
        </form>
        <form data-testid="windowed" data-lavish-question="D13">
          <label><input type="radio" name="D13" value="a" checked> One</label>
          <button type="submit" data-testid="windowed-submit">Queue answer D13</button>
        </form>
        <form data-testid="stray" action="https://example.invalid/post" method="post"><button type="submit" data-testid="stray-submit">Send</button></form>
        <form data-testid="status" data-lavish-question="D12"><label><input type="radio" name="D12" value="a"> One</label><p role="status" data-testid="status-text">Pick one first.</p></form>
        <script>
          document.addEventListener('submit', e => { if (e.target.dataset.testid === 'listened') window.lavish.queuePrompt('D11', { text: 'One', data: { question: 'D11', answer: 'a' } }); }, true);
          window.addEventListener('submit', e => { if (e.target.dataset.testid === 'windowed') window.lavish.queuePrompt('D13', { text: 'One', data: { question: 'D13', answer: 'a' } }); });
          document.querySelector('[data-testid=stray]').addEventListener('submit', e => e.stopImmediatePropagation(), true);
        </script>
        </body></html>
        """;

    // The acceptance host starts with no test user: registering ActingCurrentUser lets Host.ActAs write the attachment as Joel.
    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.AddSingleton<ActingCurrentUser>(sp => new ActingCurrentUser(sp, new CurrentUser(sp.GetRequiredService<ICurrentRequest>())));
        services.AddSingleton<ICurrentUser>(sp => sp.GetRequiredService<ActingCurrentUser>());
    };

    [OneTimeSetUp]
    public async Task AddTestDesign()
    {
        Host.ActAs(SeedIds.Users.Joel);
        using var scope = Host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IAttachmentStore>()
            .AddAsync(SeedIds.WorkItems.Ship104, DesignName, "text/html", new MemoryStream(Encoding.UTF8.GetBytes(Html)), design: true);
    }

    [Test]
    public async Task ChoiceForm_WhenSubmitted_ShouldSendOneChoiceAndPostNothing()
    {
        await OpenFrameAsync();
        await Page.GetByTestId("plain-b").CheckAsync();

        await Page.GetByTestId("plain-submit").ClickAsync();

        var sent = await SettledAsync();
        sent.Length.ShouldBe(1);
        sent[0].GetProperty("q").GetString().ShouldBe("D4");
        sent[0].GetProperty("value").GetString().ShouldBe("alternative:1");
        sent[0].GetProperty("label").GetString().ShouldBe("B. Only in Settings");
        (await Page.EvaluateAsync<string>("() => window.__marker")).ShouldBe("same page");
    }

    [Test]
    public async Task ChoiceForm_WhenItsOwnScriptCallsQueuePrompt_ShouldStillSendOneChoice()
    {
        await OpenFrameAsync();

        await Page.GetByTestId("scripted-submit").ClickAsync();

        var sent = await SettledAsync();
        sent.Length.ShouldBe(1);
        sent[0].GetProperty("q").GetString().ShouldBe("D5");
        sent[0].GetProperty("label").GetString().ShouldBe("Welcome");
    }

    [Test]
    public async Task ChoiceForm_WhenARadioChanges_ShouldSendNothing()
    {
        await OpenFrameAsync();

        await Page.GetByTestId("plain-a").CheckAsync();
        await Page.GetByTestId("plain-b").CheckAsync();
        // A later message proves the earlier ones had time to arrive: the listener sees them in order.
        await Page.EvaluateAsync("() => window.postMessage({ sl: 1, type: 'choice', marker: true }, '*')");
        await Page.WaitForFunctionAsync("() => window.__choices.length > 0");

        var sent = await SentAsync();
        sent.Length.ShouldBe(1);
        sent[0].TryGetProperty("marker", out _).ShouldBeTrue();
    }

    [Test]
    public async Task ChoiceForm_WhenItsActionPointsElsewhere_ShouldNotNavigate()
    {
        await OpenFrameAsync();
        var url = Page.Url;

        await Page.GetByTestId("elsewhere-submit").ClickAsync();

        var sent = await SettledAsync();
        sent.Length.ShouldBe(1);
        sent[0].GetProperty("q").GetString().ShouldBe("Q2");
        sent[0].GetProperty("value").GetString().ShouldBe("Only the owner");
        Page.Url.ShouldBe(url);
        (await Page.EvaluateAsync<string>("() => window.__marker")).ShouldBe("same page");
    }

    [Test]
    public async Task QueuePrompt_WhenCalled_ShouldSendTheQuestionAndAnswer()
    {
        await OpenFrameAsync();

        await Page.EvaluateAsync("() => window.lavish.queuePrompt('Q2: Admin', { text: 'Admin', data: { question: 'Q2', answer: 'Admin' } })");

        await Page.WaitForFunctionAsync("() => window.__choices.length > 0");
        var sent = await SentAsync();
        sent.Length.ShouldBe(1);
        sent[0].GetProperty("q").GetString().ShouldBe("Q2");
        sent[0].GetProperty("value").GetString().ShouldBe("Admin");
        sent[0].GetProperty("label").GetString().ShouldBe("Admin");
    }

    [Test]
    public async Task ChoiceForm_WhenItsSubmitButtonQueuesOnClick_ShouldSendOneChoice()
    {
        await OpenFrameAsync();

        await Page.GetByTestId("button-queue-submit").ClickAsync();

        (await SettledAsync()).Length.ShouldBe(1);
    }

    [Test]
    public async Task ChoiceForm_WhenPageListenersOnDocumentCaptureAndWindowQueue_ShouldSendOneChoiceEach()
    {
        await OpenFrameAsync();

        await Page.GetByTestId("listened-submit").ClickAsync();
        await Page.GetByTestId("windowed-submit").ClickAsync();

        var sent = await SettledAsync();
        sent.Select(m => m.GetProperty("q").GetString()).ShouldBe(["D11", "D13"], ignoreOrder: true);
    }

    [Test]
    public async Task QueuePrompt_WhenAskedOnAWrapperElement_ShouldFindItsQuestionAndNotThrow()
    {
        await OpenFrameAsync();

        await Page.GetByTestId("wrapper-queue").ClickAsync();

        var sent = await SettledAsync();
        sent.Length.ShouldBe(1);
        sent[0].GetProperty("q").GetString().ShouldBe("D7");
    }

    [Test]
    public async Task ChoiceForm_WhenAFormWithoutAQuestionPointsElsewhere_ShouldStillSendNothingOffSite()
    {
        await OpenFrameAsync();
        var url = Page.Url;
        var offSite = new List<string>();
        Page.Request += (_, request) => { if (request.Url.Contains("example.invalid", StringComparison.Ordinal)) offSite.Add(request.Url); };

        await Page.EvaluateAsync("() => document.querySelector('[data-testid=stray]').requestSubmit()");

        (await SettledAsync()).Length.ShouldBe(0);
        Page.Url.ShouldBe(url);
        offSite.ShouldBeEmpty();
        (await Page.EvaluateAsync<string>("() => window.__marker")).ShouldBe("same page");
    }

    [Test]
    public async Task Answers_WhenTheMapIsEmpty_ShouldNotChangeAnyFormsHeight()
    {
        await OpenFrameAsync();
        var before = await Page.EvaluateAsync<double[]>("() => [...document.querySelectorAll('form')].map(f => f.getBoundingClientRect().height)");

        await Page.EvaluateAsync("() => window.postMessage({ sl: 1, type: 'answers', answers: {} }, '*')");
        await SettledAsync();

        var after = await Page.EvaluateAsync<double[]>("() => [...document.querySelectorAll('form')].map(f => f.getBoundingClientRect().height)");
        after.ShouldBe(before);
        (await Page.EvaluateAsync<int>("() => document.querySelectorAll('[data-lavish-receipt]').length")).ShouldBe(0);
    }

    [Test]
    public async Task Answers_WhenDoneThenCleared_ShouldReEnableOnlyWhatItLockedAndRestoreThePagesStatusText()
    {
        await OpenFrameAsync();

        await Page.EvaluateAsync("() => window.postMessage({ sl: 1, type: 'answers', answers: { D9: { value: 'a', label: 'Offered', done: true }, D12: { value: 'a', label: 'One', done: true } } }, '*')");
        await Expect(Page.GetByTestId("locked-a")).ToBeDisabledAsync();
        await Expect(Page.GetByTestId("status-text")).ToHaveTextAsync("Answered \u00b7 One");
        await Page.EvaluateAsync("() => window.postMessage({ sl: 1, type: 'answers', answers: {} }, '*')");

        await Expect(Page.GetByTestId("locked-a")).ToBeEnabledAsync();
        await Expect(Page.GetByTestId("locked-b")).ToBeDisabledAsync();
        await Expect(Page.GetByTestId("status-text")).ToHaveTextAsync("Pick one first.");
    }

    [Test]
    public async Task Answers_WhenTheMapHoldsNoEntryForAFormNamedLikeAnObjectMember_ShouldNotTreatItAsAnswered()
    {
        await OpenFrameAsync();
        await Page.EvaluateAsync("() => { document.querySelector('[data-testid=plain]').setAttribute('data-lavish-question', 'toString'); window.postMessage({ sl: 1, type: 'answers', answers: {} }, '*'); }");
        await SettledAsync();

        (await Page.EvaluateAsync<int>("() => document.querySelectorAll('[data-lavish-state]').length")).ShouldBe(0);
    }

    [Test]
    public async Task QueuePrompt_WhenTheValueIsFarOverTheMessageCapInBytes_ShouldCutItToFitAndStillSend()
    {
        await OpenFrameAsync();

        await Page.EvaluateAsync("() => window.lavish.queuePrompt('Q', { text: 'Big', data: { question: 'Q9', answer: '\u6f22'.repeat(9000) } })");

        var sent = await SettledAsync();
        sent.Length.ShouldBe(1);
        (await Page.EvaluateAsync<int>("() => new TextEncoder().encode(JSON.stringify(window.__choices[0])).length")).ShouldBeLessThan(16 * 1024);
        sent[0].GetProperty("value").GetString()!.Length.ShouldBeGreaterThan(1000);
    }

    [Test]
    public async Task ChoiceForm_WhenTwoDifferentFormsArePressedInOneTask_ShouldSendBothChoices()
    {
        await OpenFrameAsync();
        await Page.GetByTestId("plain-b").CheckAsync();

        // Both submits run in one task: the scripted form queues its own prompt, the plain form relies on the derived send.
        await Page.EvaluateAsync("() => { document.querySelector('[data-testid=plain]').requestSubmit(); document.querySelector('[data-testid=scripted]').requestSubmit(); }");

        var sent = await SettledAsync();
        sent.Select(m => m.GetProperty("q").GetString()).ShouldBe(["D4", "D5"], ignoreOrder: true);
    }

    [Test]
    public async Task Answers_WhenTheColourSchemeIsDark_ShouldColourTheDoneReceiptWithTheDarkGreen()
    {
        await Page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Dark });
        await OpenFrameAsync();

        await Page.EvaluateAsync("() => window.postMessage({ sl: 1, type: 'answers', answers: { D4: { value: 'recommended', label: 'A', done: true } } }, '*')");

        await Page.WaitForFunctionAsync("() => document.querySelector('[data-testid=plain] [data-lavish-receipt]')?.textContent.startsWith('Answered')");
        (await Page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('[data-testid=plain] [data-lavish-receipt]')).color")).ShouldBe("rgb(111, 207, 155)");
    }

    [Test]
    public async Task Answers_WhenPickedThenCleared_ShouldHideThenRestoreTheAnswerButtonAndTheOriginalStatusText()
    {
        await OpenFrameAsync();
        await Page.EvaluateAsync("() => { document.querySelector('[data-testid=status-text]').textContent = 'Picked. Confirm it in the Review panel.'; }");

        await Page.EvaluateAsync("() => window.postMessage({ sl: 1, type: 'answers', answers: { D4: { value: 'recommended', label: 'A' }, D12: { value: 'a', label: 'One' } } }, '*')");
        await Expect(Page.GetByTestId("plain-submit")).ToBeHiddenAsync();
        await Expect(Page.GetByTestId("status-text")).ToHaveTextAsync("Confirm it in the panel");
        await Page.EvaluateAsync("() => window.postMessage({ sl: 1, type: 'answers', answers: {} }, '*')");

        await Expect(Page.GetByTestId("plain-submit")).ToBeVisibleAsync();
        await Expect(Page.GetByTestId("status-text")).ToHaveTextAsync("Pick one first.");
    }

    // Waits for the choices to settle: a marker posted after two frames sits behind any late duplicate, so the count is final once it arrives.
    private async Task<JsonElement[]> SettledAsync()
    {
        await Page.EvaluateAsync("() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(() => { window.postMessage({ sl: 1, type: 'choice', marker: true }, '*'); r(); })))");
        await Page.WaitForFunctionAsync("() => window.__choices.some(m => m.marker)");
        var all = await SentAsync();
        return all.Where(m => !m.TryGetProperty("marker", out _)).ToArray();
    }

    private async Task<JsonElement[]> SentAsync() =>
        JsonSerializer.Deserialize<JsonElement[]>(await Page.EvaluateAsync<string>("() => JSON.stringify(window.__choices)"))!;

    private async Task OpenFrameAsync()
    {
        var minted = await Page.APIRequest.PostAsync(
            $"/api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104/frame?name={DesignName}&reopen=true",
            new APIRequestContextOptions { Headers = new Dictionary<string, string> { ["X-ShipLean-Client"] = "design-review-choice-test" } });
        minted.Ok.ShouldBeTrue(await minted.TextAsync());
        var baseUrl = JsonDocument.Parse(await minted.TextAsync()).RootElement.GetProperty("baseUrl").GetString();
        await Page.AddInitScriptAsync(Listener);
        await Page.GotoAsync(baseUrl + DesignName);
        await Page.GetByTestId("plain").WaitForAsync();
    }
}
