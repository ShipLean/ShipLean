using Dapper;
using Npgsql;
using ShipLean.Application.Features.WorkItemDetails.Attachments;
using ShipLean.Application.Storage;
using ShipLean.Contracts;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Core;

namespace ShipLean.Application.Features.Demos.Assets;

// Reads of a project's live assets: each with the file it holds now. Ordered by kind as DemoAssetKind lists them, then by name.
// A removed asset and another project's are never in the list.
public sealed class DemoAssets(NpgsqlDataSource dataSource, AttachmentLimits limits, IViewerZone viewerZone) : IDemoAssets
{
    private const string Columns =
        """
        d.id, d.attachment_id AS attachmentId, d.name, d.kind, d.when_to_use AS whenToUse, d.source,
        a.name AS fileName, a.content_type AS contentType, a.size_bytes AS sizeBytes, a.sanitized, a.created_at AS addedAt, a.agent_name AS agentName, u.name AS uploaderName
        """;

    private const string From = "FROM demo_asset d JOIN attachment a ON a.id = d.attachment_id LEFT JOIN app_user u ON u.id = a.uploaded_by";

    private const string Live = $"SELECT {Columns} {From} WHERE d.project_id = @projectId AND d.archived_at IS NULL";

    private sealed record Row(
        Guid Id, Guid AttachmentId, string Name, string Kind, string? WhenToUse, string? Source,
        string FileName, string ContentType, long SizeBytes, bool Sanitized, DateTimeOffset AddedAt, string? AgentName, string? UploaderName);

    public async Task<DemoAssetsDto> ListAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var rows = await ReadAsync(projectId, null, cancellationToken);
        return new DemoAssetsDto(limits.MaxBytes, [.. rows.Select(r => ToDto(projectId, r))]);
    }

    public async Task<IReadOnlyList<DemoAssetFile>> FilesAsync(Guid projectId, DemoAssetKind? kind = null, CancellationToken cancellationToken = default)
        => [.. (await ReadAsync(projectId, kind, cancellationToken))
            .Select(r => new DemoAssetFile(r.Id, r.AttachmentId, r.Name, KindOf(r.Kind), r.WhenToUse, r.Source, r.FileName, r.ContentType, r.SizeBytes))];

    private async Task<IReadOnlyList<Row>> ReadAsync(Guid projectId, DemoAssetKind? kind, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<Row>(new CommandDefinition(Live, new { projectId }, cancellationToken: cancellationToken));
        return [.. rows
            .Where(r => kind is null || KindOf(r.Kind) == kind)
            .OrderBy(r => KindOf(r.Kind))
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Id)];
    }

    private DemoAssetDto ToDto(Guid projectId, Row row)
        => new(
            row.Id, row.Name, KindOf(row.Kind), row.WhenToUse, row.Source, row.FileName, row.ContentType, row.SizeBytes,
            AddedLabel(row), PreviewOf(row.ContentType, row.Sanitized),
            $"/api/projects/{projectId}/demo-assets/{row.Id}/content?v={row.AttachmentId:N}");

    // "added Fri 11 Dec 2026 by Priya Shah", or "... by Claude for Priya Shah" when an agent sent the file for them.
    private string AddedLabel(Row row)
    {
        var day = DisplayDate.DayYear(row.AddedAt, viewerZone.Zone);
        return (row.AgentName, row.UploaderName) switch
        {
            (null, null) => $"added {day}",
            (null, { } person) => $"added {day} by {person}",
            ({ } agent, null) => $"added {day} by {agent}",
            ({ } agent, { } person) => $"added {day} by {agent} for {person}",
        };
    }

    // What a browser can do with the stored type, never the file name.
    private static DemoAssetPreview PreviewOf(string contentType, bool sanitized)
    {
        var mediaType = contentType.Split(';')[0].Trim();
        if (AttachmentKinds.AudioTypes.Contains(mediaType, StringComparer.OrdinalIgnoreCase))
        {
            return DemoAssetPreview.Audio;
        }

        if (AttachmentKinds.VideoTypes.Contains(mediaType, StringComparer.OrdinalIgnoreCase))
        {
            return DemoAssetPreview.Video;
        }

        return AttachmentServing.IsInline(contentType, sanitized) ? DemoAssetPreview.Image : DemoAssetPreview.None;
    }

    private static DemoAssetKind KindOf(string stored) => Enum.Parse<DemoAssetKind>(stored, ignoreCase: true);
}
