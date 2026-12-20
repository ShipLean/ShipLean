using System.Data.Common;
using Agoda.IoC.Core;
using ShipLean.Application.Features.Demos.Prompt;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Demos.Assets;

namespace ShipLean.Application.Features.Demos.Assets;

// C6. What a sprint demo prompt lists of a project's assets, in two steps like the brand's: ChooseAsync reads before any transaction, and LinkAsync issues
// a 24 hour link for each chosen asset on the run's transaction, so a demo that rolls back leaves no link.
[RegisterPerRequest]
public sealed class DemoAssetPromptSource(IDemoAssets assets, IProjectTransferTokens tokens)
{
    // The voices and the other assets together, as bytes of prompt text.
    public const int MaxBytes = 16 * 1024;

    private const string VoiceExtension = ".safetensors";

    private static readonly TimeSpan LinkLifetime = TimeSpan.FromHours(24);

    public async Task<DemoAssetChoice> ChooseAsync(Guid projectId, string baseUrl, CancellationToken cancellationToken)
        => Pick(await assets.FilesAsync(projectId, null, cancellationToken), baseUrl);

    // Voices first (those with a note and a .safetensors file; any other voice is left out and not counted), then assets with a note, then the rest, each
    // group in the order given. It stops at the first asset that does not fit, so what is left out is always the last in that order.
    public static DemoAssetChoice Pick(IReadOnlyList<DemoAssetFile> files, string baseUrl)
    {
        var baseUrlBytes = System.Text.Encoding.UTF8.GetByteCount(baseUrl.TrimEnd('/'));
        var candidates = files.Where(IsVoice).Concat(files.Where(f => f.Kind != DemoAssetKind.Voice && HasNote(f))).Concat(files.Where(f => f.Kind != DemoAssetKind.Voice && !HasNote(f))).ToList();
        var chosen = new List<DemoAssetFile>();
        var used = 0;
        foreach (var file in candidates)
        {
            used += DemoAssetPromptBlocks.EntryBytes(file, chosen.Count + 1, baseUrlBytes);
            if (used > MaxBytes)
            {
                break;
            }

            chosen.Add(file);
        }

        return new DemoAssetChoice(chosen, candidates.Count - chosen.Count);
    }

    // Null when nothing is listed, so the prompt is the one a project without assets gets.
    public async Task<DemoPromptAssets?> LinkAsync(
        DemoAssetChoice choice, Guid projectId, Guid userId, Guid? authorizationId, string agentStamp, string baseUrl, DbTransaction transaction, CancellationToken cancellationToken)
    {
        if (choice.Files.Count == 0)
        {
            return null;
        }

        var listed = new List<DemoPromptAsset>();
        var expiresAt = DateTimeOffset.MaxValue;
        foreach (var file in choice.Files)
        {
            var issued = await tokens.IssueAsync(
                new NewProjectTransfer(ProjectTransferKind.DemoAsset, projectId, file.AttachmentId, null, file.FileName, file.ContentType, userId, authorizationId, agentStamp, LinkLifetime),
                transaction, cancellationToken);
            expiresAt = issued.ExpiresAt < expiresAt ? issued.ExpiresAt : expiresAt;
            listed.Add(new DemoPromptAsset(
                file.Name, file.Kind, file.WhenToUse, file.Source, LocalNameOf(listed.Count + 1, file), DemoAssetLinks.Download(baseUrl, issued.Token)));
        }

        return new DemoPromptAssets(listed, choice.NotListed, expiresAt);
    }

    // The name in the agent's shell, from the number alone and a clean extension. DemoAssetLinks.LocalName keeps an extension of at most 8 characters, so a
    // voice file (".safetensors" has 11) would become ".bin", which the voice loader does not read. A voice is chosen only when its file ends in ".safetensors".
    // TODO: use DemoAssetLinks.LocalName for voices too once its extension limit allows ".safetensors".
    public static string LocalNameOf(int number, DemoAssetFile file)
        => file.Kind == DemoAssetKind.Voice ? $"asset-{number}{VoiceExtension}" : DemoAssetLinks.LocalName(number, file.FileName);

    private static bool HasNote(DemoAssetFile file) => !string.IsNullOrWhiteSpace(file.WhenToUse);

    private static bool IsVoice(DemoAssetFile file)
        => file.Kind == DemoAssetKind.Voice && HasNote(file) && file.FileName.EndsWith(VoiceExtension, StringComparison.OrdinalIgnoreCase);
}
