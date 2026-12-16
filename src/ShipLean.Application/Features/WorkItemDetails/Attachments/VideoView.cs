using Agoda.IoC.Core;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Usage;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.WorkItemDetails.Attachments;

// A video attachment for its page, and the check behind counting a play. Access is as MarkdownView: any member, and an agent
// session's run log is not there to a non-admin. A live attachment that is not a video is not_video.
[RegisterPerRequest]
public sealed class VideoView(IProjectAccess access, IAttachmentStore attachments, IWorkItemStore workItems, IRunLogAttachments runLogs, IUsageScope usage)
{
    public async Task<AttachmentVideoDto> ViewAsync(Guid id, CancellationToken cancellationToken)
    {
        var attachment = await RequireVideoAsync(id, cancellationToken);
        usage.AddProperty(UsageProps.AttachmentKind, "video");
        var item = await workItems.GetAsync(attachment.WorkItemId, cancellationToken);
        var live = await attachments.ListAsync(attachment.WorkItemId, cancellationToken);
        return new AttachmentVideoDto(
            attachment, new MarkdownWorkItemDto(item.Id, item.Key, item.Title, new TypeRef(item.Type, WorkItemTypeRules.Name(item.Type))),
            [.. live.Where(a => a.Kind == AttachmentKind.Video && a.Id != attachment.Id)]);
    }

    // The same access and errors as ViewAsync, for the play count.
    public async Task CheckPlayableAsync(Guid id, CancellationToken cancellationToken)
        => await RequireVideoAsync(id, cancellationToken);

    private async Task<AttachmentDto> RequireVideoAsync(Guid id, CancellationToken cancellationToken)
    {
        var (_, role) = await access.RequireAsync(ProjectItem.Attachment, id, ProjectRole.Member, cancellationToken);
        if (await runLogs.IsHiddenAsync(id, role, cancellationToken))
        {
            throw ApiException.NotFound("That attachment does not exist.");
        }

        var (attachment, content) = await attachments.OpenAsync(id, cancellationToken);
        await using (content.Content)
        {
            return attachment.Kind == AttachmentKind.Video
                ? attachment
                : throw ApiException.NotVideo("That attachment is not a video.");
        }
    }
}
