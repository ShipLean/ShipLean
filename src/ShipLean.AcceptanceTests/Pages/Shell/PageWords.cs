using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Shell;

// Every piece of text a page holds, for a check that a word is or isn't on it: each element's own text, its title,
// aria-label and placeholder, and the tab's title. A record of what happened (an item's history, the sprint a retro was
// written in) is left out by its test id.
public static class PageWords
{
    private const string Collect = """
        (root, records) => {
            const skip = records.map(id => `[data-testid="${id}"]`).join(',');
            const found = [];
            const add = text => text?.split(/[\n\t]/).forEach(part => { if (part.trim()) found.push(part.trim()); });
            for (const element of [root, ...root.querySelectorAll('*')]) {
                if (element.closest(skip) || element.matches('script, style')) continue;
                add([...element.childNodes].filter(n => n.nodeType === Node.TEXT_NODE).map(n => n.data).join(''));
                ['title', 'aria-label', 'placeholder'].forEach(name => add(element.getAttribute(name)));
            }
            if (root === document.body) add(document.title);
            return found;
        }
        """;

    private static readonly string[] Records = [WorkItemTestIds.History, RetrosTestIds.RetroSprintName];

    // The page's content, inside the shell.
    public static Task<string[]> OfContentAsync(IPage page) =>
        page.GetByTestId(AppTestIds.ShellMain).EvaluateAsync<string[]>(Collect, Records);

    // The whole window: the content, the side menu, the top bar and anything open over them.
    public static async Task<string[]> OfWindowAsync(IPage page)
    {
        await using var body = await page.EvaluateHandleAsync("() => document.body");
        return await body.AsElement()!.EvaluateAsync<string[]>(Collect, Records);
    }
}
