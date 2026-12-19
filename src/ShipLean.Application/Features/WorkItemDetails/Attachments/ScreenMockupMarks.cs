using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.WorkItemDetails.Attachments;

// IScreenMockupMarks over IAttachmentStore: each name is found among the item's live files and marked through SetScreenMockupAsync, so the web and MCP share one set of rules.
public sealed class ScreenMockupMarks(IAttachmentStore store) : IScreenMockupMarks
{
    private const string NotFound = "not_found";

    public async Task<IReadOnlyList<ScreenMockupMarkResult>> SetAsync(Guid workItemId, IReadOnlyList<string> names, bool? screenMockup, CancellationToken cancellationToken = default, bool? design = null)
    {
        var live = await store.ListAsync(workItemId, cancellationToken);
        var results = new List<ScreenMockupMarkResult>(names.Count);
        foreach (var name in names)
        {
            var file = live.FirstOrDefault(a => a.Name == name);
            results.Add(file is null ? new ScreenMockupMarkResult(name, null, NotFound) : await SetOneAsync(file, screenMockup, design, cancellationToken));
        }

        return results;
    }

    private async Task<ScreenMockupMarkResult> SetOneAsync(AttachmentDto file, bool? screenMockup, bool? design, CancellationToken cancellationToken)
    {
        try
        {
            var marked = file;
            if (screenMockup is { } screen)
            {
                marked = await store.SetScreenMockupAsync(file.Id, screen, cancellationToken);
            }

            if (design is { } review)
            {
                marked = await store.SetDesignAsync(file.Id, review, cancellationToken);
            }

            return new ScreenMockupMarkResult(file.Name, marked.ScreenMockup, null, design is null ? null : marked.Design);
        }
        catch (ApiException ex) when (ex.Code is ApiErrorCodes.Validation or ApiErrorCodes.NotADesign)
        {
            return new ScreenMockupMarkResult(file.Name, null, ex.Message);
        }
        catch (ApiException ex) when (ex.Code == ApiErrorCodes.NotFound)
        {
            // Archived between the list and the mark.
            return new ScreenMockupMarkResult(file.Name, null, NotFound);
        }
    }
}
