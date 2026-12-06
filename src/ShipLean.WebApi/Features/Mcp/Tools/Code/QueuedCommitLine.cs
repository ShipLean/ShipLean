using System.Text.Json.Serialization;
using ShipLean.Contracts.TaskChanges;

namespace ShipLean.WebApi.Features.Mcp.Tools.Code;

// A commit waiting in the commit queue because its code host is limiting ShipLean's requests: the repository's path, the sha as
// it was sent, and the earliest ShipLean reads it (ISO 8601 UTC). It is put on the item on its own; nothing needs sending again.
public sealed record QueuedCommitLine(
    [property: JsonPropertyName("repo")] string Repo,
    [property: JsonPropertyName("sha")] string Sha,
    [property: JsonPropertyName("try_at")] string TryAt)
{
    public static QueuedCommitLine Of(QueuedCommit commit) => new(commit.Repo.Name, commit.Sha, commit.TryAt.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture));

    // The end of a tool's summary line for the commits it queued; empty when it queued none.
    public static string Suffix(IReadOnlyList<QueuedCommitLine> queued)
        => queued.Count == 0
            ? string.Empty
            : $"; {queued.Count} queued because the code host is limiting ShipLean's requests: they attach on their own from {queued.Select(q => q.TryAt).Order(StringComparer.Ordinal).First()}, nothing to send again";
}
