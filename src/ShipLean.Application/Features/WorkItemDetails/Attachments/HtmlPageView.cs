using Agoda.IoC.Core;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Usage;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.WorkItemDetails.Attachments;

// An HTML attachment for its page, on any work item. Access is the download's: any member, and an agent session's run log is not
// there to a non-admin. A live attachment that is not an HTML page is not_html. The page renders as Design's mock-ups do: a
// mockupFrame token for the attachment's work item and this viewer, served by GET /api/mockups/{token}/{name} in the sandbox.
// Each open mints a new token; it is reusable for ITransferTokens.Lifetime.
[RegisterPerRequest]
public sealed class HtmlPageView(
    IProjectAccess access, IAttachmentStore attachments, IWorkItemStore workItems, IRunLogAttachments runLogs, ITransferTokens tokens, ICurrentUser currentUser, IUsageScope usage)
{
    private const string WebStamp = "Web";

    public async Task<AttachmentFrameDto> OpenAsync(Guid id, CancellationToken cancellationToken)
    {
        var (_, role) = await access.RequireAsync(ProjectItem.Attachment, id, ProjectRole.Member, cancellationToken);
        if (await runLogs.IsHiddenAsync(id, role, cancellationToken))
        {
            throw ApiException.NotFound("That attachment does not exist.");
        }

        var (attachment, content) = await attachments.OpenAsync(id, cancellationToken);
        await using (content.Content)
        {
            if (!AttachmentKinds.IsHtmlPage(attachment.Name, attachment.ContentType))
            {
                throw ApiException.NotHtml("That attachment is not an HTML page.");
            }
        }

        usage.AddProperty(UsageProps.AttachmentKind, "html");
        var item = await workItems.GetAsync(attachment.WorkItemId, cancellationToken);
        var issued = await tokens.IssueAsync(
            new NewTransfer(TransferKind.MockupFrame, item.Id, null, item.Key, "text/html", currentUser.Id, null, WebStamp), cancellationToken);
        return new AttachmentFrameDto(
            attachment, new MarkdownWorkItemDto(item.Id, item.Key, item.Title, new TypeRef(item.Type, WorkItemTypeRules.Name(item.Type))),
            MockupFrameDto.For(issued.Token));
    }
}
