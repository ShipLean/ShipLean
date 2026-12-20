using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.AgentPanel;

// The Agent panel on a work item page: the current session's state and end, Start agent, and Retry after a capacity end.
public sealed class AgentPanelScreen(IPage page)
{
    public ILocator Panel => page.GetByTestId(AgentPanelTestIds.Panel);

    public ILocator Connection => Panel.GetByTestId(AgentPanelTestIds.Connection);

    public ILocator State => Panel.GetByTestId(AgentPanelTestIds.State);

    public ILocator Start => Panel.GetByTestId(AgentPanelTestIds.Start);

    public ILocator StartBlocked => Panel.GetByTestId(AgentPanelTestIds.StartBlocked);

    public ILocator SessionEnd => Panel.GetByTestId(AgentPanelTestIds.SessionEnd);

    public ILocator Retry => Panel.GetByTestId(AgentPanelTestIds.Retry);

    public ILocator RetryNote => Panel.GetByTestId(AgentPanelTestIds.RetryNote);

    public ILocator Earlier => Panel.GetByTestId(AgentPanelTestIds.Earlier);
}
