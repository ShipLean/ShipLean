using System.Text;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.AgentDispatch.RunLogs;

// attach_run_log: an agent holding a session token sends the tail of its own output as text. Stored the way the upload link stores it (the
// attachment agent-run-<session id>.log on the session's item, stamped with the connection's name, set as the session's run log in the same
// transaction), but the caller is already the session's creator on /mcp, so no transfer link is needed. At most 1 MiB.
public sealed class AgentSessionRunLogs(IAttachmentStore attachments) : IAgentSessionRunLogs
{
    public async Task StoreAsync(AgentSessionTokenIdentity session, string log, CancellationToken cancellationToken = default)
    {
        var bytes = Encoding.UTF8.GetBytes(log);
        if (bytes.Length == 0)
        {
            throw ApiException.Validation("The run log is empty.", "log");
        }

        if (bytes.Length > AgentRunLogLinks.MaxBytes)
        {
            throw ApiException.Validation($"A run log can be at most {AgentRunLogLinks.MaxBytes / (1024 * 1024)} MB.", "log");
        }

        await using var content = new MemoryStream(bytes, writable: false);
        var staged = await attachments.StageAsync(
            session.WorkItemId, AgentRunLogLinks.NameOf(session.SessionId), AgentRunLogLinks.ContentType, content,
            new AttachmentSource(session.ConnectionName, AttachmentSource.AgentLogUploadVia), AgentRunLogLinks.MaxBytes, cancellationToken);
        await attachments.CommitStagedAsync(
            session.WorkItemId, [staged],
            (transaction, ct) => AgentRunLogs.SetRunLogAsync(transaction, session.SessionId, session.WorkItemId, staged.Id, ct), cancellationToken);
    }
}
