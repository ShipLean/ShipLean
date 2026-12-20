using ShipLean.AcceptanceTests.Harness;
using ShipLean.TestSupport;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Rituals;

// The new ritual form: name, schedule picker with the server's preview beside it, prompt and Save.
public sealed class RitualFormPage(IPage page)
{
    public ILocator Form => page.GetByTestId(RitualsTestIds.Form);

    public ILocator Name => page.GetByTestId(RitualsTestIds.FormName);

    public ILocator Prompt => page.GetByTestId(RitualsTestIds.FormPrompt);

    public ILocator ScheduleKind => page.GetByTestId(RitualsTestIds.ScheduleKind);

    public ILocator ScheduleCron => page.GetByTestId(RitualsTestIds.ScheduleCron);

    public ILocator ScheduleError => page.GetByTestId(RitualsTestIds.ScheduleError);

    public ILocator PreviewText => page.GetByTestId(RitualsTestIds.PreviewText);

    public ILocator PreviewCron => page.GetByTestId(RitualsTestIds.PreviewCron);

    public ILocator PreviewNextRuns => page.GetByTestId(RitualsTestIds.PreviewNextRun);

    public ILocator SaveButton => page.GetByTestId(RitualsTestIds.FormSave);

    public async Task OpenNewAsync(string projectKey)
    {
        await page.GotoAsync($"/p/{projectKey}/rituals/new");
        await Assertions.Expect(Name).ToBeVisibleAsync();
    }

    public async Task FillAsync(string name, string prompt)
    {
        await Name.FillAsync(name);
        await Prompt.FillAsync(prompt);
    }

    // Picks "Custom cron (UTC)" and types the cron, which the server then previews.
    public async Task UseCustomCronAsync(string cron)
    {
        await ScheduleKind.SelectOptionAsync("custom");
        await ScheduleCron.FillAsync(cron);
    }

    // Saves and waits for the create call; the form then goes to the new ritual's page.
    public async Task<IResponse> SaveAsync() =>
        await page.RunAndWaitForApiAsync(
            $"/api/projects/{SeedIds.Projects.Ship}/rituals", "POST", () => SaveButton.ClickAsync());
}
