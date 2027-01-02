namespace ShipLean.Contracts.Prompts;

public interface IPromptWrites
{
    // expected: what the caller read as in use (save_prompt's based_on, or the page's basedOn). A different version in use, or a
    // different built-in when one is named, is a conflict. Null skips the check, which a built-in update does not allow.
    Task<PromptSavedDto> SaveAsync(Guid projectId, PromptKey key, PromptSaveDto save, PromptBase? expected = null, CancellationToken cancellationToken = default);

    Task<PromptSavedDto> UseBuiltInAsync(Guid projectId, PromptKey key, CancellationToken cancellationToken = default);

    Task<PromptSavedDto> UseVersionAsync(Guid projectId, PromptKey key, int number, CancellationToken cancellationToken = default);

    // builtIn: the built-in@ ref the caller saw the change against. Null skips the check.
    Task<PromptSavedDto> KeepMineAsync(Guid projectId, PromptKey key, string? builtIn = null, CancellationToken cancellationToken = default);
}
