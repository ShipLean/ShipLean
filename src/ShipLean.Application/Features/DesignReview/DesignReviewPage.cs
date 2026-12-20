using Agoda.IoC.Core;
using Dapper;
using Npgsql;
using ShipLean.Application.Identity;
using ShipLean.Contracts;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.Core;

namespace ShipLean.Application.Features.DesignReview;

// GET .../design/reviews/{itemKey}?name=: the access check first, then the design review gate, then the page composed from the three read interfaces
// (answers, comments and the agent tab), each of which a lane replaces. The design's own part (which version, how many, who uploaded it) is read here.
[RegisterPerRequest]
public sealed class DesignReviewPage(
    IProjectAccess access,
    IDesignReviewGate gate,
    NpgsqlDataSource dataSource,
    IDesignAnswerReads answers,
    IDesignCommentReads comments,
    IDesignAgentReads agent,
    TimeProvider clock,
    IViewerZone viewerZone) : IDesignReviewPage
{
    private const string FeatureSql = "SELECT id, key, title FROM work_item WHERE project_id = @projectId AND type = 'feature' AND key = @itemKey";

    // The live row of the name with its number among every row of that name (archived ones included), oldest first.
    private const string DesignSql =
        """
        SELECT id, design, createdAt, uploadedBy, version, versions FROM (
            SELECT a.id, a.design, a.created_at AS createdAt, a.archived_at AS archivedAt, coalesce(a.agent_name, u.name) AS uploadedBy,
                   row_number() OVER (ORDER BY a.created_at, a.id)::int AS version, count(*) OVER ()::int AS versions
            FROM attachment a LEFT JOIN app_user u ON u.id = a.uploaded_by
            WHERE a.work_item_id = @featureId AND a.name = @name) AS rows
        WHERE archivedAt IS NULL
        """;

    public async Task<DesignReviewDto> GetAsync(Guid projectId, string itemKey, string? name, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw ApiException.Validation("Say which design to review: name is required.");
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var feature = await connection.QuerySingleOrDefaultAsync<FeatureRow>(new CommandDefinition(FeatureSql, new { projectId, itemKey }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("There is no such Feature in this project.");
        var live = await connection.QuerySingleOrDefaultAsync<DesignRow>(new CommandDefinition(DesignSql, new { featureId = feature.Id, name }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("There is no such design on this Feature.");
        if (!live.Design)
        {
            throw ApiException.NotADesign("That file is not marked as a design to review.");
        }

        var design = new DesignVersionDto(
            name, live.Id, live.Version, live.Versions, DisplayDate.Relative(new DateTimeOffset(DateTime.SpecifyKind(live.CreatedAt, DateTimeKind.Utc)), clock.GetUtcNow(), viewerZone.Zone), live.UploadedBy);
        // The Agent section goes first: reading it settles a stale batch, and the Sent flags of the answers and comments must see that.
        var agentSection = await agent.AgentAsync(projectId, feature.Id, name, cancellationToken);
        return new DesignReviewDto(
            new DesignReviewFeatureDto(feature.Id, feature.Key, feature.Title),
            design,
            await answers.AsksAsync(feature.Id, name, cancellationToken),
            await answers.AnswersAsync(feature.Id, name, cancellationToken),
            await comments.CommentsAsync(feature.Id, name, cancellationToken),
            agentSection,
            DesignAgentName.Value);
    }

    private sealed record FeatureRow(Guid Id, string Key, string Title);

    private sealed record DesignRow(Guid Id, bool Design, DateTime CreatedAt, string? UploadedBy, int Version, int Versions);
}
