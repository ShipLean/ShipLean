using ShipLean.Contracts.Prompts;

namespace ShipLean.Application.Features.Prompts.Files;

// TODO: replaced by the database reads of prompt files, with the prompt_file tool. Nothing calls it until then.
public sealed class PromptFileReadsStub : IPromptFileReads
{
    public Task<(PromptFile File, string BuiltInHash)> OpenAsync(
        Guid? projectId, PromptKey key, PromptVersionRef versionRef, string name, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("Prompt files can't be opened yet.");
}
