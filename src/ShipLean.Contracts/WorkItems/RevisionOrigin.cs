namespace ShipLean.Contracts.WorkItems;

// Who a write came from: a person using the app, the Jira import, a GitHub or GitLab webhook (no person: the revision names
// the pull or merge request instead), or a board automation (the person who started it, with the agent's name).
public enum RevisionOrigin
{
    User,
    Jira,
    Webhook,
    Automation,
}
