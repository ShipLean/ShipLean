using Dapper;
using Npgsql;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos.Assets;

namespace ShipLean.TestSupport.Builders;

// Arranges one demo asset with parameterised SQL: its file as an attachment row owned by the project (no work item) with its bytes in the blob store under
// attachments/<id>, and the demo_asset row that holds it. Defaults: name "Arranged asset", kind Other, no note or source, a file "file.bin" of 3 bytes,
// added by Priya on 2026-12-11 10:00 UTC with no agent, live.
public sealed class DemoAssetBuilder(Guid projectId)
{
    private Guid _id = Guid.NewGuid();
    private string _name = "Arranged asset";
    private DemoAssetKind _kind = DemoAssetKind.Other;
    private string? _whenToUse;
    private string? _source;
    private string _fileName = "file.bin";
    private string _contentType = "application/octet-stream";
    private byte[] _bytes = [1, 2, 3];
    private Guid _addedBy = SeedIds.Users.Priya;
    private string? _agentName;
    private DateTimeOffset _addedAt = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);
    private bool _sanitized;
    private bool _removed;

    public DemoAssetBuilder WithId(Guid id)
    {
        _id = id;
        return this;
    }

    public DemoAssetBuilder WithName(string name)
    {
        _name = name;
        return this;
    }

    public DemoAssetBuilder OfKind(DemoAssetKind kind)
    {
        _kind = kind;
        return this;
    }

    public DemoAssetBuilder WithNote(string? whenToUse)
    {
        _whenToUse = whenToUse;
        return this;
    }

    public DemoAssetBuilder WithSource(string? source)
    {
        _source = source;
        return this;
    }

    public DemoAssetBuilder WithFile(string fileName, string contentType, byte[] bytes)
    {
        _fileName = fileName;
        _contentType = contentType;
        _bytes = bytes;
        return this;
    }

    public DemoAssetBuilder AddedBy(Guid userId)
    {
        _addedBy = userId;
        return this;
    }

    // The file was sent by this agent for the user who added it.
    public DemoAssetBuilder SentByAgent(string agentName)
    {
        _agentName = agentName;
        return this;
    }

    public DemoAssetBuilder AddedAt(DateTimeOffset addedAt)
    {
        _addedAt = addedAt;
        return this;
    }

    // The stored SVG was cleaned when it was saved (attachment.sanitized).
    public DemoAssetBuilder Sanitized()
    {
        _sanitized = true;
        return this;
    }

    public DemoAssetBuilder Removed()
    {
        _removed = true;
        return this;
    }

    // Returns the asset's id and its file's id.
    public async Task<(Guid AssetId, Guid AttachmentId)> InsertAsync(NpgsqlConnection connection, IBlobStore blobs)
    {
        var attachmentId = Guid.NewGuid();
        var storageRef = $"attachments/{attachmentId}";
        using (var content = new MemoryStream(_bytes))
        {
            await blobs.PutAsync(storageRef, content, _contentType, CancellationToken.None);
        }

        await connection.ExecuteAsync(
            """
            INSERT INTO attachment (id, project_id, name, content_type, size_bytes, storage_ref, uploaded_by, created_at, agent_name, sanitized)
            VALUES (@attachmentId, @projectId, @fileName, @contentType, @size, @storageRef, @addedBy, @addedAt, @agentName, @sanitized)
            """,
            new { attachmentId, projectId, fileName = _fileName, contentType = _contentType, size = (long)_bytes.Length, storageRef, addedBy = _addedBy, addedAt = _addedAt, agentName = _agentName, sanitized = _sanitized });
        await connection.ExecuteAsync(
            """
            INSERT INTO demo_asset (id, project_id, attachment_id, name, kind, when_to_use, source, created_by, created_at, updated_by, updated_at, archived_at)
            VALUES (@id, @projectId, @attachmentId, @name, @kind, @whenToUse, @source, @addedBy, @addedAt, @addedBy, @addedAt, @archivedAt)
            """,
            new
            {
                id = _id, projectId, attachmentId, name = _name, kind = char.ToLowerInvariant(_kind.ToString()[0]) + _kind.ToString()[1..],
                whenToUse = _whenToUse, source = _source, addedBy = _addedBy, addedAt = _addedAt, archivedAt = _removed ? _addedAt : (DateTimeOffset?)null,
            });
        return (_id, attachmentId);
    }
}
