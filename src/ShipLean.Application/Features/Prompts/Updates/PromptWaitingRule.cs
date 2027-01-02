namespace ShipLean.Application.Features.Prompts.Updates;

// The one definition of waiting, for the menu's count and the page: a version that did not start from the current built-in, whose
// project has not kept its own text over it. The count and the BuiltInUpdated status apply it to the version in use.
public static class PromptWaitingRule
{
    public static bool IsBehind(string baseHash, string? keptHash, string currentHash) => baseHash != currentHash && keptHash != currentHash;
}
