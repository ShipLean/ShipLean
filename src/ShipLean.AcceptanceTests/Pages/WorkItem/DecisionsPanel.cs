using System.Text.RegularExpressions;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.WorkItem;

// The Decisions and questions section of the work item page. Rows are picked by their label text (D1, Q2). Posting
// actions return the POST response, as DiscussionPanel.PostAsync does.
public sealed class DecisionsPanel(IPage page, Guid itemId)
{
    private string DecisionsPath => $"/api/work-items/{itemId}/decisions";

    private string QuestionsPath => $"/api/work-items/{itemId}/questions";

    // Section frame and header
    public ILocator Section => page.GetByTestId(AsksTestIds.Section);

    public ILocator Loading => page.GetByTestId(AsksTestIds.Loading);

    public ILocator LoadFailed => page.GetByTestId(AsksTestIds.LoadFailed);

    public ILocator Header => page.GetByTestId(AsksTestIds.Header);

    public ILocator Count => page.GetByTestId(AsksTestIds.Count);

    public ILocator WaitingOn => page.GetByTestId(AsksTestIds.WaitingOn);

    public ILocator Summary => page.GetByTestId(AsksTestIds.Summary);

    public ILocator FoldToggle => page.GetByTestId(AsksTestIds.FoldToggle);

    public ILocator Empty => page.GetByTestId(AsksTestIds.Empty);

    public ILocator BulkConfirm => page.GetByTestId(AsksTestIds.BulkConfirm);

    // Rows
    public ILocator DecisionRows => Section.GetByTestId(AsksTestIds.DecisionRow);

    public ILocator QuestionRows => Section.GetByTestId(AsksTestIds.QuestionRow);

    public ILocator DecisionRow(int n) =>
        DecisionRows.Filter(new() { Has = page.GetByTestId(AsksTestIds.DecisionLabel).Filter(new() { HasTextRegex = new Regex($"^D{n}$") }) });

    public ILocator QuestionRow(int q) =>
        QuestionRows.Filter(new() { Has = page.GetByTestId(AsksTestIds.QuestionLabel).Filter(new() { HasTextRegex = new Regex($"^Q{q}$") }) });

    // Inside one decision row
    public ILocator Answer(int n) => DecisionRow(n).GetByTestId(AsksTestIds.DecisionAnswer);

    // The answer text alone: on a withdrawn decision only this is struck through, not its "Was" label.
    public ILocator AnswerValue(int n) => DecisionRow(n).GetByTestId(AsksTestIds.DecisionAnswerValue);

    public ILocator Tag(int n) => DecisionRow(n).GetByTestId(AsksTestIds.DecisionTag);

    public ILocator StateLine(int n) => DecisionRow(n).GetByTestId(AsksTestIds.DecisionState);

    public ILocator ConfirmButton(int n) => DecisionRow(n).GetByTestId(AsksTestIds.DecisionConfirm);

    public ILocator ChangeButton(int n) => DecisionRow(n).GetByTestId(AsksTestIds.DecisionChangeButton);

    public ILocator DiscussButton(int n) => DecisionRow(n).GetByTestId(AsksTestIds.DecisionDiscussButton);

    public ILocator MoreButton(int n) => DecisionRow(n).GetByTestId(AsksTestIds.DecisionMore);

    public ILocator WithdrawItem(int n) => DecisionRow(n).GetByTestId(AsksTestIds.DecisionWithdraw);

    public ILocator CopyLinkItem(int n) => DecisionRow(n).GetByTestId(AsksTestIds.DecisionCopyLink);

    public ILocator HistoryToggle(int n) => DecisionRow(n).GetByTestId(AsksTestIds.DecisionHistoryToggle);

    public ILocator History(int n) => DecisionRow(n).GetByTestId(AsksTestIds.DecisionHistory);

    // Change form
    public ILocator ChangeForm(int n) => DecisionRow(n).GetByTestId(AsksTestIds.DecisionChange);

    public ILocator ChangeOptions(int n) => ChangeForm(n).GetByTestId(AsksTestIds.ChangeOption);

    public ILocator ChangeOwnInput(int n) => ChangeForm(n).GetByTestId(AsksTestIds.ChangeOwnInput);

    public ILocator ChangeNote(int n) => ChangeForm(n).GetByTestId(AsksTestIds.ChangeNote);

    public ILocator ChangeSave(int n) => ChangeForm(n).GetByTestId(AsksTestIds.ChangeSave);

    public ILocator ChangeCancel(int n) => ChangeForm(n).GetByTestId(AsksTestIds.ChangeCancel);

    public ILocator ChangeSettledWarning(int n) => ChangeForm(n).GetByTestId(AsksTestIds.ChangeSettledWarning);

    public ILocator ChangeError(int n) => ChangeForm(n).GetByTestId(AsksTestIds.ChangeError);

    // Discuss form
    public ILocator DiscussForm(int n) => DecisionRow(n).GetByTestId(AsksTestIds.DecisionDiscuss);

    public ILocator DiscussInput(int n) => DiscussForm(n).GetByTestId(AsksTestIds.DiscussInput);

    public ILocator DiscussPost(int n) => DiscussForm(n).GetByTestId(AsksTestIds.DiscussPost);

    public ILocator DiscussCancel(int n) => DiscussForm(n).GetByTestId(AsksTestIds.DiscussCancel);

    public ILocator DiscussError(int n) => DiscussForm(n).GetByTestId(AsksTestIds.DiscussError);

    // Inside one question row
    public ILocator QuestionStateChip(int q) => QuestionRow(q).GetByTestId(AsksTestIds.QuestionState);

    public ILocator ReplyButton(int q) => QuestionRow(q).GetByTestId(AsksTestIds.QuestionReply);

    public ILocator ReplyInput(int q) => QuestionRow(q).GetByTestId(AsksTestIds.QuestionReplyInput);

    public ILocator ReplyPost(int q) => QuestionRow(q).GetByTestId(AsksTestIds.QuestionReplyPost);

    public ILocator ReplyCancel(int q) => QuestionRow(q).GetByTestId(AsksTestIds.QuestionReplyCancel);

    public ILocator ReplyError(int q) => QuestionRow(q).GetByTestId(AsksTestIds.QuestionReplyError);

    public ILocator QuestionMore(int q) => QuestionRow(q).GetByTestId(AsksTestIds.QuestionMore);

    public ILocator QuestionWithdraw(int q) => QuestionRow(q).GetByTestId(AsksTestIds.QuestionWithdraw);

    public ILocator QuestionWithdrawError(int q) => QuestionRow(q).GetByTestId(AsksTestIds.QuestionWithdrawError);

    public ILocator QuestionAnswer(int q) => QuestionRow(q).GetByTestId(AsksTestIds.QuestionAnswer);

    public ILocator QuestionAnswerLink(int q) => QuestionRow(q).GetByTestId(AsksTestIds.QuestionAnswerLink);

    // Feature roll-up, History rail and Discussion
    public ILocator RollUpRows => page.GetByTestId(AsksTestIds.WaitingChildRow);

    public ILocator RailAskLines => page.GetByTestId(AsksTestIds.HistoryLine);

    public ILocator CommentAskTags => page.GetByTestId(AsksTestIds.CommentAskTag);

    // The chips on Discussion comments of one kind: answer ("Answer to Q1"), changed ("D1 changed") or about ("On D1").
    // Picked by the chip's wording, as AG0046 bans attribute selectors.
    public ILocator CommentAskTag(string kind) => CommentAskTags.Filter(new()
    {
        HasTextRegex = kind switch
        {
            "answer" => new Regex("^Answer to "),
            "changed" => new Regex(" changed$"),
            "about" => new Regex("^On "),
            _ => throw new ArgumentException($"Unknown comment ask tag kind {kind}.", nameof(kind)),
        },
    });

    // History rail lines for one badge (D1, Q2) and kind (raised, edited, confirmed, changed, withdrawn, asked, answered).
    // Picked by the line's wording ("confirmed D1", "withdrew D1"), as AG0046 bans attribute selectors.
    public ILocator RailAskLine(string badge, string kind) =>
        RailAskLines.Filter(new() { HasTextRegex = new Regex($"{(kind == "withdrawn" ? "withdrew" : kind)} {Regex.Escape(badge)}(?![0-9])") });

    // The Feature roll-up row of one child, by its key.
    public ILocator RollUpRow(string key) => RollUpRows.Filter(new() { HasTextRegex = new Regex($"{Regex.Escape(key)}(?![0-9])") });

    // Toasts on the page (the section toasts on a failed or undone write); filter by text.
    public ILocator Toasts => page.GetByTestId(ComponentTestIds.ToastHost).GetByTestId(ComponentTestIds.Toast);

    // One-shot read of the row's data-state (open, confirmed, changed or withdrawn). It does not retry: never use it right after a
    // write. Assert with Expect(DecisionRow(n)).ToHaveAttributeAsync("data-state", ...) instead.
    public Task<string?> RowState(int n) => DecisionRow(n).GetAttributeAsync("data-state");

    // One-shot read of the chip text ("Needs an answer", "✓ Answered" or "Withdrawn"). It does not retry: never use it right after a
    // write. Assert with Expect(QuestionStateChip(q)).ToHaveTextAsync(...) instead.
    public Task<string> QuestionState(int q) => QuestionStateChip(q).InnerTextAsync();

    // Opens the section when it is folded.
    public async Task ExpandAsync()
    {
        if (await FoldToggle.GetAttributeAsync("aria-expanded") == "false") await FoldToggle.ClickAsync();
    }

    // Clicks Confirm on an open decision; returns the POST .../decisions/confirm response.
    public Task<IResponse> ConfirmAsync(int n) =>
        page.RunAndWaitForApiAsync($"{DecisionsPath}/confirm", "POST", () => ConfirmButton(n).ClickAsync());

    // Clicks the bulk "Confirm N recommended" button; returns the same response.
    public Task<IResponse> ConfirmAllAsync() =>
        page.RunAndWaitForApiAsync($"{DecisionsPath}/confirm", "POST", () => BulkConfirm.ClickAsync());

    // Opens the change form, picks the option at index (recommended, alternatives..., [current], own last), optionally
    // writes a note, saves. Returns the POST response (.../confirm or .../{n}/change). It waits for a POST, so it hangs when none
    // is sent: the client posts nothing when the picked answer equals the current one on a settled decision, or when own is blank.
    // Use SaveUnchangedAsync for those cases.
    public async Task<IResponse> ChangeAsync(int n, int option, string? note = null)
    {
        await ChangeButton(n).ClickAsync();
        await ChangeOptions(n).Nth(option).CheckAsync();
        return await SaveChangeAsync(n, note);
    }

    // Opens the change form, writes an own answer, optionally a note, saves.
    public async Task<IResponse> ChangeAsync(int n, string ownText, string? note = null)
    {
        await ChangeButton(n).ClickAsync();
        await ChangeOptions(n).Last.CheckAsync();
        await ChangeOwnInput(n).FillAsync(ownText);
        return await SaveChangeAsync(n, note);
    }

    // Opens the change form, keeps the pre-selected answer and clicks Save without waiting for a response. For the no-POST cases
    // (unchanged answer, blank own); assert the outcome on ChangeError or the row afterwards.
    public async Task SaveUnchangedAsync(int n)
    {
        await ChangeButton(n).ClickAsync();
        await ChangeSave(n).ClickAsync();
    }

    // Opens the discuss form and posts; returns the POST .../{n}/discuss response.
    public async Task<IResponse> DiscussAsync(int n, string text)
    {
        await DiscussButton(n).ClickAsync();
        await DiscussInput(n).FillAsync(text);
        return await page.RunAndWaitForApiAsync($"{DecisionsPath}/{n}/discuss", "POST", () => DiscussPost(n).ClickAsync());
    }

    // Decision row menu, Withdraw D<n>; returns the POST .../{n}/withdraw response.
    public async Task<IResponse> WithdrawAsync(int n)
    {
        await MoreButton(n).ClickAsync();
        return await page.RunAndWaitForApiAsync($"{DecisionsPath}/{n}/withdraw", "POST", () => WithdrawItem(n).ClickAsync());
    }

    // Question row menu, Withdraw Q<q>; returns the POST .../{q}/withdraw response.
    public async Task<IResponse> WithdrawQuestionAsync(int q)
    {
        await QuestionMore(q).ClickAsync();
        return await page.RunAndWaitForApiAsync($"{QuestionsPath}/{q}/withdraw", "POST", () => QuestionWithdraw(q).ClickAsync());
    }

    // Clicks Reply, types the answer, posts; returns the POST .../{q}/answer response.
    public async Task<IResponse> ReplyAsync(int q, string text)
    {
        await ReplyButton(q).ClickAsync();
        await ReplyInput(q).FillAsync(text);
        return await page.RunAndWaitForApiAsync($"{QuestionsPath}/{q}/answer", "POST", () => ReplyPost(q).ClickAsync());
    }

    private async Task<IResponse> SaveChangeAsync(int n, string? note)
    {
        if (note is not null) await ChangeNote(n).FillAsync(note);
        // Recommended with no note on an open decision posts to confirm; every other save posts to {n}/change.
        return await page.RunAndWaitForResponseAsync(
            () => ChangeSave(n).ClickAsync(),
            r => r.Request.Method == "POST" && new Uri(r.Url).AbsolutePath is var path
                && (path == $"{DecisionsPath}/{n}/change" || path == $"{DecisionsPath}/confirm"));
    }
}
