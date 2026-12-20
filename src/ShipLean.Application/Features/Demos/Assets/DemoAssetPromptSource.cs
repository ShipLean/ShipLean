using System.Data.Common;
using System.Text;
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

    // A link's token is 32 random bytes in base64url. Feature code can't reach the generator (Agents.Stores), so a test pins this length against a real link.
    private const int TokenLength = 43;

    private const string VoiceExtension = ".safetensors";

    private static readonly TimeSpan LinkLifetime = TimeSpan.FromHours(24);

    public async Task<DemoAssetChoice> ChooseAsync(Guid projectId, string baseUrl, CancellationToken cancellationToken)
        => Pick(await assets.FilesAsync(projectId, null, cancellationToken), baseUrl);

    // Voices first (those with a note and a .safetensors file; any other voice is left out and not counted), then assets with a note, then the rest, each
    // group in the order given. Each asset is added only if the voices and assets blocks, rendered for it and those before it, stay within 16 KB with links
    // as long as real ones and the sentence that counts what is left. It stops at the first asset that does not fit, so what is left out is always the end.
    public static DemoAssetChoice Pick(IReadOnlyList<DemoAssetFile> files, string baseUrl)
    {
        var candidates = files.Where(IsVoice).Concat(files.Where(f => f.Kind != DemoAssetKind.Voice && HasNote(f))).Concat(files.Where(f => f.Kind != DemoAssetKind.Voice && !HasNote(f))).ToList();
        var token = new string('x', TokenLength);
        var chosen = new List<DemoAssetFile>();
        foreach (var file in candidates)
        {
            var trial = new List<DemoAssetFile>([.. chosen, file]);
            if (Bytes(trial, candidates.Count - trial.Count, baseUrl, token) > MaxBytes)
            {
                break;
            }

            chosen.Add(file);
        }

        return new DemoAssetChoice(chosen, candidates.Count - chosen.Count);
    }

    private static int Bytes(IReadOnlyList<DemoAssetFile> files, int notListed, string baseUrl, string token)
    {
        var listed = new DemoPromptAssets(
            [.. files.Select((f, i) => new DemoPromptAsset(f.Name, f.Kind, f.WhenToUse, f.Source, DemoAssetLinks.LocalName(i + 1, f.FileName), DemoAssetLinks.Download(baseUrl, token)))],
            notListed,
            DateTimeOffset.UnixEpoch);
        return Encoding.UTF8.GetByteCount(DemoAssetPromptBlocks.Voices(listed)) + Encoding.UTF8.GetByteCount(DemoAssetPromptBlocks.Assets(listed));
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
                file.Name, file.Kind, file.WhenToUse, file.Source, DemoAssetLinks.LocalName(listed.Count + 1, file.FileName), DemoAssetLinks.Download(baseUrl, issued.Token)));
        }

        return new DemoPromptAssets(listed, choice.NotListed, expiresAt);
    }

    private static bool HasNote(DemoAssetFile file) => !string.IsNullOrWhiteSpace(file.WhenToUse);

    private static bool IsVoice(DemoAssetFile file)
        => file.Kind == DemoAssetKind.Voice && HasNote(file) && file.FileName.EndsWith(VoiceExtension, StringComparison.OrdinalIgnoreCase);
}
