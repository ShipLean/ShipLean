namespace ShipLean.Contracts.Prompts;

public interface IPromptFileReads
{
    // projectId null reads a built-in only. An unknown version or name is not_found, the latter listing the names there are.
    // BuiltInHash is what the serving row of this open records: the named built-in's full hash, else the current built-in's.
    Task<(PromptFile File, string BuiltInHash)> OpenAsync(
        Guid? projectId, PromptKey key, PromptVersionRef versionRef, string name, CancellationToken cancellationToken = default);
}
