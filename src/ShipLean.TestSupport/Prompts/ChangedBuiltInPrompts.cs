using ShipLean.Contracts.Prompts;

namespace ShipLean.TestSupport.Prompts;

// A test double for IBuiltInPrompts: wraps the real one and returns the given text (and its hash) for the chosen keys.
// Tests swap it in with ConfigureTestServices to simulate a new ShipLean release that changed a built-in, its files or both.
public sealed class ChangedBuiltInPrompts(
    IBuiltInPrompts inner,
    IReadOnlyDictionary<PromptKey, string> changed,
    IReadOnlyDictionary<PromptKey, IReadOnlyList<PromptFile>>? changedFiles = null) : IBuiltInPrompts
{
    public IReadOnlyList<PromptStageFacts> Stages => inner.Stages;

    public IReadOnlyList<PromptFacts> All => inner.All;

    public string ServerInstructions => inner.ServerInstructions;

    public IReadOnlyList<PromptBuiltInOnlyDto> BuiltInOnly => inner.BuiltInOnly;

    public PromptFacts Facts(PromptKey key) => inner.Facts(key);

    public string Text(PromptKey key) => changed.TryGetValue(key, out var text) ? text : inner.Text(key);

    public IReadOnlyList<PromptFile> Files(PromptKey key)
        => changedFiles is not null && changedFiles.TryGetValue(key, out var files) ? files : inner.Files(key);

    public string Hash(PromptKey key)
        => changed.ContainsKey(key) || changedFiles?.ContainsKey(key) == true ? PromptHash.Of(Text(key), Files(key)) : inner.Hash(key);
}
