using ShipLean.AcceptanceTests.Harness;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Rituals;

// One ritual's page: its runs, the open run with its question, closing message, reply box and Stop, and the mark on the menu item.
// The run panel is found by its test id, and what is inside a row or the panel by the ids they share.
public sealed class RitualDetailPage(IPage page, string projectKey, Guid projectId, Guid ritualId)
{
    public ILocator Body => page.GetByTestId(RitualsTestIds.PageBody);

    public ILocator RunNow => page.GetByTestId(RitualsTestIds.RunNow);

    public ILocator RunNowError => page.GetByTestId(RitualsTestIds.RunNowError);

    public ILocator Rows => page.GetByTestId(RitualsTestIds.RunRow);

    public ILocator Panel => page.GetByTestId(RitualsTestIds.RunPanel);

    public ILocator PanelChip => Panel.GetByTestId(RitualsTestIds.RunStateChip);

    public ILocator Question => Panel.GetByTestId(RitualsTestIds.RunQuestion);

    public ILocator ReplyText => Panel.GetByTestId(RitualsTestIds.RunReplyText);

    public ILocator ReplySend => Panel.GetByTestId(RitualsTestIds.RunReplySend);

    public ILocator Answered => Panel.GetByTestId(RitualsTestIds.RunAnswered);

    public ILocator Closing => Panel.GetByTestId(RitualsTestIds.RunClosing);

    public ILocator Stop => Panel.GetByTestId(RitualsTestIds.RunStop);

    public ILocator StopConfirm => page.GetByTestId(RitualsTestIds.RunStopConfirm);

    public ILocator Stopping => Panel.GetByTestId(AgentPanelTestIds.Stopping);

    public ILocator MenuMark => page.GetByTestId(RitualsTestIds.MenuMark);

    public string Path => $"/p/{projectKey}/rituals/{ritualId}";

    public async Task OpenAsync()
    {
        await page.GotoAsync(Path);
        await Assertions.Expect(Body).ToBeVisibleAsync();
    }

    // Run now asks the server and, when it starts a run, opens it. The answer is returned so a test can read a refusal.
    public Task<IResponse> RunNowAsync() =>
        page.RunAndWaitForApiAsync($"/api/projects/{projectId}/rituals/{ritualId}/run-now", "POST", () => RunNow.ClickAsync());

    // Opening a run as an admin marks it seen: the click returns the answer to that.
    public Task<IResponse> OpenRunAndMarkSeenAsync(ILocator row) => PostAfterAsync("/seen", () => row.ClickAsync());

    public Task<IResponse> SendReplyAsync() => PostAfterAsync("/reply", () => ReplySend.ClickAsync());

    public async Task<IResponse> ConfirmStopAsync()
    {
        await Stop.ClickAsync();
        return await PostAfterAsync("/stop", () => StopConfirm.ClickAsync());
    }

    private Task<IResponse> PostAfterAsync(string tail, Func<Task> action) =>
        page.RunAndWaitForResponseAsync(
            action,
            response => response.Request.Method == "POST"
                && new Uri(response.Url).AbsolutePath.StartsWith($"/api/projects/{projectId}/rituals/{ritualId}/runs/", StringComparison.Ordinal)
                && new Uri(response.Url).AbsolutePath.EndsWith(tail, StringComparison.Ordinal));
}
