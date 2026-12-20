using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.DesignReview.Frames;

// POST .../design/reviews/{itemKey}/frame: the access check first, then the review gate (Design and design review on), then the Feature, then a
// designFrame token for that Feature and this viewer. Each open mints a new one; it is reusable for ITransferTokens.Lifetime. The named file must be
// a live design on the Feature, so a page cannot ask for review frames of files nobody marked.
public sealed class DesignFrames(IProjectAccess access, IDesignReviewGate gate, IDesignMockupReads reads, ITransferTokens tokens, ICurrentUser currentUser, NpgsqlDataSource dataSource)
{
    public const string WebStamp = "Web";
    public const string BasePath = "/api/design-frames/";

    private const string SelectLiveDesign = "SELECT EXISTS (SELECT 1 FROM attachment WHERE work_item_id = @workItemId AND name = @name AND design AND archived_at IS NULL)";

    public async Task<MockupFrameDto> OpenAsync(Guid projectId, string itemKey, string name, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        var feature = await reads.FeatureAsync(projectId, itemKey, cancellationToken);
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            if (!await connection.ExecuteScalarAsync<bool>(new CommandDefinition(SelectLiveDesign, new { workItemId = feature.Id, name }, cancellationToken: cancellationToken)))
            {
                throw ApiException.NotADesign("That file is not marked as a design.");
            }
        }

        var issued = await tokens.IssueAsync(
            new NewTransfer(TransferKind.DesignFrame, feature.Id, null, feature.Key, "text/html", currentUser.Id, null, WebStamp), cancellationToken);
        return new MockupFrameDto($"{BasePath}{issued.Token}/");
    }
}
