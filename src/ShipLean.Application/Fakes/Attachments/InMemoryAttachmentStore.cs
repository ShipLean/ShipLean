using System.Data.Common;
using ShipLean.Application.Fakes.WorkItems;
using ShipLean.Application.Features.WorkItemDetails.Attachments;
using ShipLean.Application.Storage;
using ShipLean.Contracts;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.Core;

namespace ShipLean.Application.Fakes.Attachments;

// Attachment rows in memory, bytes in the injected IBlobStore under an opaque ref the store makes up (a re-import writes a new ref and swaps to it once the put succeeds). Arrange the work
// items and users it knows with AddWorkItem (AddFeature for a Feature, the only item whose files can be marked as screen mock-ups) and AddUser before use. Archiving marks the entry and leaves the blob.
// Publishes no events. An import never changes the archived mark.
public sealed class InMemoryAttachmentStore(ICurrentUser currentUser, IBlobStore blobs, TimeProvider time, IViewerZone viewerZone) : IAttachmentStore
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _commits = new(1, 1);
    private readonly HashSet<Guid> _workItems = [];
    private readonly HashSet<Guid> _features = [];
    private readonly Dictionary<Guid, UserRef> _users = [];
    private readonly List<Entry> _entries = [];

    public void AddWorkItem(Guid workItemId)
    {
        lock (_gate)
        {
            _workItems.Add(workItemId);
        }
    }

    public void AddFeature(Guid workItemId)
    {
        lock (_gate)
        {
            _workItems.Add(workItemId);
            _features.Add(workItemId);
        }
    }

    public void AddUser(UserRef user)
    {
        lock (_gate)
        {
            _users[user.Id] = user;
        }
    }

    public Task<IReadOnlyList<AttachmentDto>> ListAsync(Guid workItemId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            RequireWorkItem(workItemId);
            IReadOnlyList<AttachmentDto> attachments = _entries
                .Where(e => e.WorkItemId == workItemId && !e.Archived)
                .OrderBy(e => e.CreatedAt).ThenBy(e => e.Sequence)
                .Select(ToDto)
                .ToList();
            return Task.FromResult(attachments);
        }
    }

    public async Task<AttachmentDto> AddAsync(Guid workItemId, string name, string contentType, Stream content, AttachmentSource? source = null, CancellationToken cancellationToken = default, bool? screenMockup = null, bool? design = null)
    {
        var cleanName = RequireName(name);
        lock (_gate)
        {
            RequireWorkItem(workItemId);
        }

        var id = Guid.NewGuid();
        var storageRef = NewRef();
        var size = await blobs.PutAsync(storageRef, content, contentType, cancellationToken);
        lock (_gate)
        {
            var mark = ScreenMockupRules.Resolve(screenMockup, PreviousMark(workItemId, cleanName), _features.Contains(workItemId), cleanName, contentType);
            var designMark = DesignMarkRules.Resolve(design, PreviousDesign(workItemId, cleanName), _features.Contains(workItemId), cleanName, contentType);
            foreach (var old in _entries.Where(e => e.WorkItemId == workItemId && !e.Archived && e.Name == cleanName))
            {
                old.Archived = true;
            }

            var entry = new Entry(id, workItemId, cleanName, contentType, size, storageRef, currentUser.Id, time.GetUtcNow(), _entries.Count) { Source = source, ScreenMockup = mark, Design = designMark };
            _entries.Add(entry);
            return ToDto(entry);
        }
    }

    public async Task<StagedAttachment> StageAsync(Guid workItemId, string name, string contentType, Stream content, AttachmentSource? source = null, long? maxBytes = null, CancellationToken cancellationToken = default, bool? screenMockup = null, bool? design = null)
    {
        var cleanName = RequireName(name);
        lock (_gate)
        {
            RequireWorkItem(workItemId);
        }

        var storageRef = NewRef();
        await using var limited = maxBytes is { } max ? new CountingLimitStream(content, max) : null;
        var size = await blobs.PutAsync(storageRef, limited ?? content, contentType, cancellationToken);
        return new StagedAttachment(Guid.NewGuid(), workItemId, cleanName, contentType, size, storageRef, false, null, source, screenMockup, design);
    }

    // Commits one at a time. The hook runs first, on a transaction with no connection; the rows are applied under the gate only once it returns, so a throw changes nothing.
    public async Task<IReadOnlyList<AttachmentDto>> CommitStagedAsync(Guid workItemId, IReadOnlyList<StagedAttachment> staged, Func<DbTransaction, CancellationToken, Task>? inTransaction = null, CancellationToken cancellationToken = default)
    {
        if (staged.Count == 0)
        {
            throw ApiException.Validation("There are no attachments to commit.");
        }

        if (staged.Any(s => s.WorkItemId != workItemId))
        {
            throw ApiException.Validation("Every attachment in a batch must belong to the same work item.");
        }

        if (staged.Select(s => s.Name).Distinct(StringComparer.Ordinal).Count() != staged.Count)
        {
            throw ApiException.Validation("A batch cannot hold two attachments with the same name.");
        }

        await _commits.WaitAsync(cancellationToken);
        try
        {
            lock (_gate)
            {
                RequireWorkItem(workItemId);
            }

            if (inTransaction is not null)
            {
                await inTransaction(new InMemoryTransaction(), cancellationToken);
            }

            lock (_gate)
            {
                var names = staged.Select(s => s.Name).ToHashSet(StringComparer.Ordinal);
                var marks = staged.ToDictionary(s => s.Name, s => ScreenMockupRules.Resolve(s.ScreenMockup, PreviousMark(workItemId, s.Name), _features.Contains(workItemId), s.Name, s.ContentType), StringComparer.Ordinal);
                foreach (var old in _entries.Where(e => e.WorkItemId == workItemId && !e.Archived && names.Contains(e.Name)))
                {
                    old.Archived = true;
                }

                var designMarks = staged.ToDictionary(s => s.Name, s => DesignMarkRules.Resolve(s.Design, PreviousDesign(workItemId, s.Name), _features.Contains(workItemId), s.Name, s.ContentType), StringComparer.Ordinal);
                var added = new List<AttachmentDto>();
                foreach (var row in staged)
                {
                    var entry = new Entry(row.Id, workItemId, row.Name, row.ContentType, row.SizeBytes, row.StorageRef, currentUser.Id, time.GetUtcNow(), _entries.Count) { Source = row.Source, ScreenMockup = marks[row.Name], Design = designMarks[row.Name] };
                    _entries.Add(entry);
                    added.Add(ToDto(entry));
                }

                return added;
            }
        }
        finally
        {
            _commits.Release();
        }
    }

    public async Task<(AttachmentDto Attachment, BlobContent Content)> OpenAsync(Guid id, CancellationToken cancellationToken = default)
    {
        AttachmentDto dto;
        string storageRef;
        lock (_gate)
        {
            var entry = Live(id);
            dto = ToDto(entry);
            storageRef = entry.StorageRef;
        }

        var blob = await blobs.GetAsync(storageRef, cancellationToken) ?? throw ApiException.NotFound("That attachment does not exist.");
        return (dto, blob);
    }

    public Task<AttachmentDto> SetScreenMockupAsync(Guid id, bool screenMockup, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            var entry = Live(id);
            if (entry.ScreenMockup != screenMockup)
            {
                if (screenMockup)
                {
                    ScreenMockupRules.RequireMarkable(_features.Contains(entry.WorkItemId), entry.Name, entry.ContentType);
                }

                entry.ScreenMockup = screenMockup;
            }

            return Task.FromResult(ToDto(entry));
        }
    }

    public Task<AttachmentDto> SetDesignAsync(Guid id, bool design, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            var entry = Live(id);
            if (entry.Design != design)
            {
                if (design)
                {
                    DesignMarkRules.RequireMarkable(_features.Contains(entry.WorkItemId), entry.Name, entry.ContentType);
                }

                entry.Design = design;
            }

            return Task.FromResult(ToDto(entry));
        }
    }

    private bool PreviousDesign(Guid workItemId, string name)
        => _entries.Any(e => e.WorkItemId == workItemId && !e.Archived && e.Name == name && e.Design);

    // Call inside the lock: whether the live file of this name, if any, is marked.
    private bool PreviousMark(Guid workItemId, string name)
        => _entries.Any(e => e.WorkItemId == workItemId && !e.Archived && e.Name == name && e.ScreenMockup);

    public Task ArchiveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            Live(id).Archived = true;
            return Task.CompletedTask;
        }
    }

    public async Task<Guid> ImportAsync(Guid workItemId, ImportedAttachment attachment, Stream content, CancellationToken cancellationToken = default)
    {
        var cleanName = RequireName(attachment.Name);
        lock (_gate)
        {
            RequireWorkItem(workItemId);
            if (attachment.UploadedById is { } uploader && !_users.ContainsKey(uploader))
            {
                throw ApiException.NotFound("That user does not exist.");
            }
        }

        var storageRef = NewRef();
        var size = await blobs.PutAsync(storageRef, content, attachment.ContentType, cancellationToken);
        lock (_gate)
        {
            var existing = Find(workItemId, attachment);
            if (existing is null)
            {
                existing = new Entry(Guid.NewGuid(), workItemId, cleanName, attachment.ContentType, size, storageRef, attachment.UploadedById, attachment.CreatedAt, _entries.Count)
                {
                    OriginalSystem = attachment.OriginalSystem,
                    OriginalSystemId = attachment.OriginalSystemId,
                };
                _entries.Add(existing);
            }
            else
            {
                existing.Name = cleanName;
                existing.ContentType = attachment.ContentType;
                existing.SizeBytes = size;
                existing.StorageRef = storageRef;
            }

            return existing.Id;
        }
    }

    // Call inside the lock.
    private Entry? Find(Guid workItemId, ImportedAttachment attachment)
        => _entries.FirstOrDefault(e => e.WorkItemId == workItemId
            && e.OriginalSystem == attachment.OriginalSystem && e.OriginalSystemId == attachment.OriginalSystemId);

    private static string NewRef() => $"attachments/{Guid.NewGuid():N}";

    private static string RequireName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw ApiException.Validation("An attachment needs a name.");
        }

        return name.Trim();
    }

    private void RequireWorkItem(Guid workItemId)
    {
        if (!_workItems.Contains(workItemId))
        {
            throw ApiException.NotFound("That work item does not exist.");
        }
    }

    private Entry Live(Guid id)
        => _entries.FirstOrDefault(e => e.Id == id && !e.Archived) ?? throw ApiException.NotFound("That attachment does not exist.");

    private AttachmentDto ToDto(Entry entry)
        => new(
            entry.Id, entry.WorkItemId, entry.Name, entry.ContentType, entry.SizeBytes,
            entry.UploadedById is { } id && _users.TryGetValue(id, out var user) ? user : null,
            entry.CreatedAt, DisplayDate.Relative(entry.CreatedAt, time.GetUtcNow(), viewerZone.Zone), $"/api/attachments/{entry.Id}/content",
            AttachmentKinds.Of(entry.Name, entry.ContentType), 0, entry.Source?.AgentName, entry.Source?.Via, null, entry.ScreenMockup, entry.Design);

    private sealed class Entry(Guid id, Guid workItemId, string name, string contentType, long sizeBytes, string storageRef, Guid? uploadedById, DateTimeOffset createdAt, int sequence)
    {
        public Guid Id { get; } = id;

        public Guid WorkItemId { get; } = workItemId;

        public string Name { get; set; } = name;

        public string ContentType { get; set; } = contentType;

        public long SizeBytes { get; set; } = sizeBytes;

        public string StorageRef { get; set; } = storageRef;

        public Guid? UploadedById { get; } = uploadedById;

        public DateTimeOffset CreatedAt { get; } = createdAt;

        public int Sequence { get; } = sequence;

        public bool Archived { get; set; }

        public bool ScreenMockup { get; set; }

        public bool Design { get; set; }

        public AttachmentSource? Source { get; init; }

        public string? OriginalSystem { get; init; }

        public string? OriginalSystemId { get; init; }
    }
}
