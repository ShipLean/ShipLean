using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.AgentPanel;

// The Agent panel on a work item page: the current session's state and end, Start agent, and Retry after a capacity end.
public sealed class AgentPanelScreen(IPage page)
{
    public ILocator Panel => page.GetByTestId(AgentPanelTestIds.Panel);

    public ILocator Connection => Panel.GetByTestId(AgentPanelTestIds.Connection);

    // The current session, not the ones folded under Earlier sessions.
    public ILocator Current => Panel.GetByTestId(AgentPanelTestIds.Current);

    public ILocator State => Current.GetByTestId(AgentPanelTestIds.State);

    public ILocator Stop => Panel.GetByTestId(AgentPanelTestIds.Stop);

    public ILocator Stopping => Panel.GetByTestId(AgentPanelTestIds.Stopping);

    // What the automation's run came to.
    public ILocator Result => Current.GetByTestId(AgentPanelTestIds.Result);

    public ILocator Start => Panel.GetByTestId(AgentPanelTestIds.Start);

    public ILocator StartBlocked => Panel.GetByTestId(AgentPanelTestIds.StartBlocked);

    public ILocator SessionEnd => Current.GetByTestId(AgentPanelTestIds.SessionEnd);

    public ILocator Retry => Panel.GetByTestId(AgentPanelTestIds.Retry);

    public ILocator RetryNote => Panel.GetByTestId(AgentPanelTestIds.RetryNote);

    public ILocator Earlier => Panel.GetByTestId(AgentPanelTestIds.Earlier);
}
