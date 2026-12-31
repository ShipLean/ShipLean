namespace ShipLean.Contracts.Prompts;

// Why a built-in update can't merge a file on its own (D11).
public enum PromptFileNeedsYou { BothChanged, YouRemoved, BuiltInRemoved }
