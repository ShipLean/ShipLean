using System.Data.Common;

namespace ShipLean.Contracts.Agents;

// Links to a project's file (a demo asset). TransferTokens implements it beside ITransferTokens; ClaimAsync and ReleaseAsync there also take a demoAssetUpload token.
public interface IProjectTransferTokens
{
    Task<IssuedTransfer> IssueAsync(NewProjectTransfer transfer, DbTransaction? transaction = null, CancellationToken cancellationToken = default);

    // Null when the token is unknown, of another kind, expired, its agent authorization was revoked, or its user is disabled or has changed security stamp.
    // A demoAssetUpload token that was spent is not found either.
    Task<ProjectTransferGrant?> FindAsync(ProjectTransferKind kind, string token, CancellationToken cancellationToken = default);
}
