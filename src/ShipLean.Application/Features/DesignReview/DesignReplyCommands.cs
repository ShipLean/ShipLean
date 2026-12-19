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
        if (reply.Replies.Count == 0)
        {
            throw ApiException.Validation("Send at least one reply.", "replies");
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
