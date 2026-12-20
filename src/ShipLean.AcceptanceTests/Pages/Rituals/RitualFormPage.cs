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

    public ILocator ScheduleTime => page.GetByTestId(RitualsTestIds.ScheduleTime);

    public ILocator Day(string label) => page.GetByTestId(RitualsTestIds.ScheduleDay).Filter(new() { HasText = label });

    // Picks "On days of the week" and clicks each day (the picker starts with Monday on), then types the time.
    public async Task PickDaysOfWeekAsync(IReadOnlyList<string> moreDays, string time)
    {
        await ScheduleKind.SelectOptionAsync("daysOfWeek");
        foreach (var day in moreDays)
        {
            await Day(day).ClickAsync();
        }
        await ScheduleTime.FillAsync(time);
    }

    // The picker shows the kind, the time and exactly these days again.
    public async Task ExpectPickedAsync(string kind, string time, IReadOnlyList<string> on, IReadOnlyList<string> off)
    {
        await Assertions.Expect(ScheduleKind).ToHaveValueAsync(kind);
        await Assertions.Expect(ScheduleTime).ToHaveValueAsync(time);
        foreach (var day in on)
        {
            await Assertions.Expect(Day(day)).ToHaveAttributeAsync("aria-pressed", "true");
        }
        foreach (var day in off)
        {
            await Assertions.Expect(Day(day)).ToHaveAttributeAsync("aria-pressed", "false");
        }
    }

    // Saves and waits for the create call; the form then goes to the new ritual's page.
    public async Task<IResponse> SaveAsync() =>
        await page.RunAndWaitForApiAsync(
            $"/api/projects/{SeedIds.Projects.Ship}/rituals", "POST", () => SaveButton.ClickAsync());
}
