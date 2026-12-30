using ShipLean.Contracts.Prompts;

namespace ShipLean.Application.Features.Prompts.Files;

public sealed class PromptFileText : IPromptFileText
{
    public string For(PromptFile file, string agent) => PromptFilesBlock.TextFor(file, agent);
}
