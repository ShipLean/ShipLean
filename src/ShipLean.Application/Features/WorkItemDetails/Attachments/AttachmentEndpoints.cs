using ShipLean.Application.Storage;
using Agoda.IoC.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using ShipLean.Application.Uploads;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.WorkItemDetails.Attachments;

// What the attachment endpoints do: the access check first, then the store. Any member lists, uploads, downloads and archives, except that an
// agent session's run log is listed, downloaded and archived by project admins only (D10): to anyone else it is not there.
[RegisterPerRequest]
public sealed class AttachmentEndpoints(IProjectAccess access, AttachmentStore store, AttachmentLimits limits, IRunLogAttachments runLogs, IUsageScope usage)
{
    public async Task<IReadOnlyList<AttachmentDto>> ListAsync(Guid workItemId, CancellationToken cancellationToken)
    {
        var (_, role) = await access.RequireAsync(ProjectItem.WorkItem, workItemId, ProjectRole.Member, cancellationToken);
        var hidden = await runLogs.HiddenAsync(workItemId, role, cancellationToken);
        return [.. (await store.ListAsync(workItemId, cancellationToken)).Where(a => !hidden.Contains(a.Id))];
    }

    // Access first; only then is the body read, as multipart sections straight into the store (nothing is buffered or spooled).
    // The request is capped at the per-file limit plus the room multipart framing needs, so an oversize body fails at about the limit.
    public async Task<AttachmentDto> UploadAsync(Guid workItemId, HttpRequest request, bool? screenMockup, bool? design, CancellationToken cancellationToken)
    {
        await access.RequireAsync(ProjectItem.WorkItem, workItemId, ProjectRole.Member, cancellationToken);
        var boundary = MultipartUpload.BoundaryOf(request) ?? throw ApiException.Validation("Choose a file to attach.");
        MultipartUpload.CapBody(request, limits.MaxBytes);
        var section = await MultipartUpload.NextFileSectionAsync(new MultipartReader(boundary, request.Body), cancellationToken)
            ?? throw ApiException.Validation("Choose a file to attach.");
        var added = await store.AddAsync(workItemId, FileNameOf(section), section.ContentType ?? string.Empty, new UnreadableUploadStream(section.Body), cancellationToken: cancellationToken, screenMockup: screenMockup, design: design);
        usage.AddProperty(UsageProps.ScreenMockup, added.ScreenMockup);
        return added;
    }

    private static string FileNameOf(MultipartSection section)
    {
        var disposition = ContentDispositionHeaderValue.Parse(section.ContentDisposition);
        return (disposition.FileNameStar.HasValue ? disposition.FileNameStar.Value : HeaderUtilities.RemoveQuotes(disposition.FileName).Value) ?? string.Empty;
    }

    // The caller disposes the content.
    public async Task<(AttachmentDto Attachment, BlobContent Content, bool Inline)> DownloadAsync(Guid id, CancellationToken cancellationToken)
    {
        var (_, role) = await access.RequireAsync(ProjectItem.Attachment, id, ProjectRole.Member, cancellationToken);
        if (await runLogs.IsHiddenAsync(id, role, cancellationToken))
        {
            throw ApiException.NotFound("That attachment does not exist.");
        }

        return await store.OpenServedAsync(id, cancellationToken);
    }

    // Marking works whether or not the project has Design on (D28). Unmarking always works; marking needs a Feature and a picture or HTML page.
    public async Task<AttachmentDto> SetScreenMockupAsync(Guid id, bool screenMockup, CancellationToken cancellationToken)
    {
        var (_, role) = await access.RequireAsync(ProjectItem.Attachment, id, ProjectRole.Member, cancellationToken);
        if (await runLogs.IsHiddenAsync(id, role, cancellationToken))
        {
            throw ApiException.NotFound("That attachment does not exist.");
        }

        var marked = await store.SetScreenMockupAsync(id, screenMockup, cancellationToken);
        usage.AddProperty(UsageProps.Enabled, screenMockup);
        return marked;
    }

    public async Task ArchiveAsync(Guid id, CancellationToken cancellationToken)
    {
        var (_, role) = await access.RequireAsync(ProjectItem.Attachment, id, ProjectRole.Member, cancellationToken);
        if (await runLogs.IsHiddenAsync(id, role, cancellationToken))
        {
            throw ApiException.NotFound("That attachment does not exist.");
        }

        await store.ArchiveAsync(id, cancellationToken);
    }
}
