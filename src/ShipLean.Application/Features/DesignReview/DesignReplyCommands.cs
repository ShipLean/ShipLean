using Agoda.IoC.Core;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.DesignReview.Agent;
using ShipLean.Contracts;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.DesignReview;

// reply_to_design over MCP (C5): an agent that works a design without the relay answers the comments it was given, in the shape of the reply block. Access first, then the gate,
// then the design; every id must be a comment on that design, and nothing is written if one is not.
[RegisterPerRequest]
public sealed class DesignReplyCommands(IProjectAccess access, IDesignReviewGate gate, NpgsqlDataSource dataSource, DesignReplyApplier applier, IDesignReviewEvents events) : IDesignReplyCommands
{
    private const string FeatureSql = "SELECT id FROM work_item WHERE project_id = @projectId AND type = 'feature' AND key = @itemKey";

    public async Task<DesignRepliedDto> ReplyAsync(Guid projectId, string itemKey, string designName, DesignAgentReply reply, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        var items = reply.Replies;
        if (items.Count == 0 || items.Count > DesignReviewLimits.BatchItems || items.Any(i => i.Comment == Guid.Empty || i.Reply.Length == 0 || i.Reply.Length > DesignReviewLimits.CommentBody)
            || items.Select(i => i.Comment).Distinct().Count() != items.Count)
        {
            throw ApiException.Validation($"Each reply needs a comment id (once each) and a reply of 1 to {DesignReviewLimits.CommentBody} characters; send 1 to {DesignReviewLimits.BatchItems}.", "replies");
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var featureId = await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(FeatureSql, new { projectId, itemKey }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("There is no such Feature.");
        DesignReplyOutcome outcome;
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            outcome = await applier.ApplyAsync(connection, transaction, featureId, designName, null, reply, requireAll: true, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        await events.ChangedAsync(projectId, featureId, designName, DesignReviewChange.Comments, cancellationToken: cancellationToken);
        return new DesignRepliedDto(outcome.Replied, outcome.Resolved);
    }
}
