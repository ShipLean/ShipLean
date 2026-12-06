using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Code;

// What add_commits answers: Added are the commits now on the item, Skipped the ones it already had. Sha is the full sha ShipLean resolved.
// Queued are the ones the code host would not read yet (it is limiting ShipLean's requests): they are put on the item on their own.
public sealed record AddCommitsResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("item")] string Item,
    [property: JsonPropertyName("added")] IReadOnlyList<AddedCommit> Added,
    [property: JsonPropertyName("skipped")] IReadOnlyList<AddedCommit> Skipped,
    [property: JsonPropertyName("queued")] IReadOnlyList<QueuedCommitLine> Queued) : McpResult(Project, OpenUrl);
