using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Agents;

// Instance settings > Agents: the connection rows and the add/edit form, relay and Cursor.
public sealed class InstanceAgentsScreen(IPage page)
{
    public ILocator Rows => page.GetByTestId(SettingsTestIds.AgentsRow);

    public ILocator Row(string name) => Rows.Filter(new LocatorFilterOptions { Has = page.GetByTestId(SettingsTestIds.AgentsName).Filter(new LocatorFilterOptions { HasText = name }) });

    public ILocator Panel => page.GetByTestId(SettingsTestIds.AgentsPanel);

    public ILocator Add => page.GetByTestId(SettingsTestIds.AgentsAdd);

    public ILocator TypeLinear => page.GetByTestId(SettingsTestIds.AgentsTypeLinear);

    public ILocator TypeCursor => page.GetByTestId(SettingsTestIds.AgentsTypeCursor);

    public ILocator FormName => page.GetByTestId(SettingsTestIds.AgentsFormName);

    public ILocator FormUrl => page.GetByTestId(SettingsTestIds.AgentsFormUrl);

    public ILocator FormKey => page.GetByTestId(SettingsTestIds.AgentsFormKey);

    public ILocator FormKeySaved => page.GetByTestId(SettingsTestIds.AgentsFormKeySaved);

    public ILocator FormKeyReplace => page.GetByTestId(SettingsTestIds.AgentsFormKeyReplace);

    public ILocator FormAuthPerson => page.GetByTestId(SettingsTestIds.AgentsFormAuthPerson);

    public ILocator FormAuthKey => page.GetByTestId(SettingsTestIds.AgentsFormAuthKey);

    public ILocator FormPool => page.GetByTestId(SettingsTestIds.AgentsFormPool);

    public ILocator FormModel => page.GetByTestId(SettingsTestIds.AgentsFormModel);

    public ILocator FormAgentOrigin => page.GetByTestId(SettingsTestIds.AgentsFormAgentOrigin);

    public ILocator FormAutoPr => page.GetByTestId(SettingsTestIds.AgentsFormAutoPr);

    public ILocator FormDemo => page.GetByTestId(SettingsTestIds.AgentsFormDemo);

    public ILocator FormMaxLive => page.GetByTestId(SettingsTestIds.AgentsFormMaxLive);

    public ILocator FormSave => page.GetByTestId(SettingsTestIds.AgentsFormSave);

    public ILocator FieldError => page.GetByTestId(SettingsTestIds.AgentsFieldError);

    public static ILocator Edit(ILocator row) => row.GetByTestId(SettingsTestIds.AgentsEdit);

    public static ILocator TypeBadge(ILocator row) => row.GetByTestId(SettingsTestIds.AgentsTypeBadge);

    public static ILocator Endpoint(ILocator row) => row.GetByTestId(SettingsTestIds.AgentsEndpoint);

    public static ILocator ApiKeyLast4(ILocator row) => row.GetByTestId(SettingsTestIds.AgentsApiKeyLast4);

    public static ILocator RunsAs(ILocator row) => row.GetByTestId(SettingsTestIds.AgentsRunsAs);

    public static ILocator Limit(ILocator row) => row.GetByTestId(SettingsTestIds.AgentsLimit);

    public static ILocator Model(ILocator row) => row.GetByTestId(SettingsTestIds.AgentsModel);

    public static ILocator Health(ILocator row) => row.GetByTestId(SettingsTestIds.AgentsConnectionHealth);

    public static ILocator TestConnection(ILocator row) => row.GetByTestId(SettingsTestIds.AgentsConnectionTest);

    public static ILocator TestResult(ILocator row) => row.GetByTestId(SettingsTestIds.AgentsConnectionTestResult);

    public async Task OpenAsync()
    {
        await page.GotoAsync(Harness.Links.InstanceSettings("agents"));
        await Add.WaitForAsync();
    }
}
