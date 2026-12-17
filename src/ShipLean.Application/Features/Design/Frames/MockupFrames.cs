using Agoda.IoC.Core;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Design;

namespace ShipLean.Application.Features.Design.Frames;

// POST .../design/mockups/{itemKey}/frame: the access check first, then the Feature (which applies the Design gate), then a mockupFrame
// token for that Feature and this viewer. Each open mints a new one; it is reusable for ITransferTokens.Lifetime.
[RegisterPerRequest]
public sealed class MockupFrames(IProjectAccess access, IDesignMockupReads reads, ITransferTokens tokens, ICurrentUser currentUser)
{
    public const string WebStamp = "Web";

    public async Task<MockupFrameDto> OpenAsync(Guid projectId, string itemKey, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        var feature = await reads.FeatureAsync(projectId, itemKey, cancellationToken);
        var issued = await tokens.IssueAsync(
            new NewTransfer(TransferKind.MockupFrame, feature.Id, null, feature.Key, "text/html", currentUser.Id, null, WebStamp), cancellationToken);
        return new MockupFrameDto($"/api/mockups/{issued.Token}/");
    }
}
