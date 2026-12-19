using System.Data.Common;
using ShipLean.Contracts.Blobs;

namespace ShipLean.Contracts.Attachments;

// A work item's files; the bytes live in IBlobStore. Stores trust their caller: endpoints check IProjectAccess and the size limit first.
public interface IAttachmentStore
{
    // Attachments not archived, oldest first. Throws NotFound for an unknown work item.
    Task<IReadOnlyList<AttachmentDto>> ListAsync(Guid workItemId, CancellationToken cancellationToken = default);

    // design follows the same rules for the design mark (D19; a page can be both), and a new version of a design-marked name publishes DesignReviewChanged (Version) after the commit.
    // True needs an HTML page on a Feature, else NotADesign.
    // screenMockup null keeps the mark of the live file this one replaces (a new name is unmarked); true or false sets it. True needs a Feature and a file MockupFiles.CanMark accepts, else Validation, and nothing is stored.
    // Uploaded by ICurrentUser; source names the agent and tool when one attached it. A Markdown file up to 1 MB also stores its text for search.
    // Throws NotFound for an unknown work item, Validation for a blank name or for the name of a live agent run log on the item (D10: only its agent-log link replaces it).
    Task<AttachmentDto> AddAsync(Guid workItemId, string name, string contentType, Stream content, AttachmentSource? source = null, CancellationToken cancellationToken = default, bool? screenMockup = null, bool? design = null);

    // The caller disposes the content. Throws NotFound when the attachment is archived or missing.
    Task<(AttachmentDto Attachment, BlobContent Content)> OpenAsync(Guid id, CancellationToken cancellationToken = default);

    // Hides the attachment; the row and its blob stay. Throws NotFound for an unknown or archived attachment.
    Task ArchiveAsync(Guid id, CancellationToken cancellationToken = default);

    // Idempotent upsert keyed on work item + original system + id; returns the row id. Keeps the uploader and created time, replaces name, type and bytes on a re-run, and never changes the archived mark.
    // A re-run writes the bytes to a new blob and swaps the row to it only after that succeeds, so a failed stream keeps the old bytes. Throws NotFound for an unknown work item or uploader id.
    Task<Guid> ImportAsync(Guid workItemId, ImportedAttachment attachment, Stream content, CancellationToken cancellationToken = default);

    // AddAsync up to the row: the name and type rules, the byte limit (maxBytes when given, else the file limit; the message names the limit used),
    // the blob, the search text. No row changes, nothing is archived, nothing is published, and no database connection is held while the bytes are written.
    // Throws NotFound for an unknown work item, Validation for a blank name or an oversize file.
    Task<StagedAttachment> StageAsync(Guid workItemId, string name, string contentType, Stream content, AttachmentSource? source = null, long? maxBytes = null, CancellationToken cancellationToken = default, bool? screenMockup = null, bool? design = null);

    // Writes the rows of staged files in one transaction under the item lock: each live row of the same name is archived, the new rows are inserted,
    // then inTransaction runs on the same transaction; if it throws, nothing changes. Publishes AttachmentsChanged once after the commit.
    // The item total counts the live files whose names are not in the batch plus the batch, so a replacement set counts only itself.
    // Throws Validation for an empty batch, a repeated name, a row of another item, a total over the item limit, or the name of a live agent run log
    // on the item unless every row comes through the agent-log link (AttachmentSource.AgentLogUploadVia).
    Task<IReadOnlyList<AttachmentDto>> CommitStagedAsync(Guid workItemId, IReadOnlyList<StagedAttachment> staged, Func<DbTransaction, CancellationToken, Task>? inTransaction = null, CancellationToken cancellationToken = default);

    // Marks or unmarks a live file as a screen mock-up. True needs a Feature and a file MockupFiles.CanMark accepts (Validation otherwise); false always works.
    // Setting the value it already has changes nothing. Writes no history, publishes AttachmentsChanged. Throws NotFound for an unknown or archived attachment.
    Task<AttachmentDto> SetScreenMockupAsync(Guid id, bool screenMockup, CancellationToken cancellationToken = default);

    // Marks or unmarks a live file as a design to review. True needs an HTML page on a Feature (NotADesign otherwise); false always works.
    // Setting the value it already has changes nothing. Writes no history, publishes AttachmentsChanged. Throws NotFound for an unknown or archived attachment.
    Task<AttachmentDto> SetDesignAsync(Guid id, bool design, CancellationToken cancellationToken = default);
}
