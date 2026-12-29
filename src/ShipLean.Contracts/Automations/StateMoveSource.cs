namespace ShipLean.Contracts.Automations;

// Who or what changes an item's state.
public enum StateMoveSource
{
    Person,
    Agent,
    Webhook,
    Import,
    Bulk,
    Automation,
}
