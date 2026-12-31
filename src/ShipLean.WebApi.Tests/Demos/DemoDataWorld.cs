using Dapper;
using Npgsql;
using ShipLean.Contracts.Refs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Retros;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Demos;

// A project of its own with rows arranged straight into the database, for the demo data readers.
internal sealed class DemoDataWorld(NpgsqlConnection connection, ArrangedProject project)
{
    private static readonly Guid Joel = SeedIds.Users.Joel;

    public NpgsqlConnection Connection { get; } = connection;

    public ArrangedProject Project { get; } = project;

    public RetroSeed Seed { get; } = new(connection, project.Id);

    public async Task<Guid> ItemAsync(
        string type, string title, Guid? parent = null, string? state = null, Guid? sprint = null, decimal? points = null, string? description = null,
        string[]? criteria = null, string[]? tags = null)
    {
        var builder = new WorkItemBuilder(Project.Id).WithType(type).WithTitle(title);
        if (parent is { } parentId)
        {
            builder.WithParent(parentId);
        }
        if (state is not null)
        {
            builder.WithStateNamed(state);
        }
        if (sprint is { } sprintId)
        {
            builder.WithSprint(sprintId);
        }
        if (points is { } value)
        {
            builder.WithPoints(value);
        }
        if (tags is not null)
        {
            builder.WithTags(tags);
        }
        var id = await builder.InsertAsync(Connection);
        if (description is not null)
        {
            await Connection.ExecuteAsync("UPDATE work_item SET description = @description WHERE id = @id", new { id, description });
        }
        if (criteria is not null)
        {
            await Connection.ExecuteAsync(
                "UPDATE work_item SET acceptance_criteria = @criteria::jsonb WHERE id = @id",
                new { id, criteria = System.Text.Json.JsonSerializer.Serialize(criteria.Select(text => new { text, done = false })) });
        }
        return id;
    }

    public async Task<string> KeyAsync(Guid id)
        => (await Connection.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id }))!;

    public async Task SetAsync(Guid id, string goal)
        => await Connection.ExecuteAsync("UPDATE work_item SET goal = @goal WHERE id = @id", new { id, goal });

    public async Task FinishedAtAsync(Guid id, DateTimeOffset at)
        => await Connection.ExecuteAsync("UPDATE work_item SET state_changed_at = @at WHERE id = @id", new { id, at });

    public async Task CreatedAtAsync(DateTimeOffset at, params Guid[] ids)
    {
        foreach (var id in ids)
        {
            await Connection.ExecuteAsync(
                "UPDATE work_item SET created_at = @at WHERE id = @id; UPDATE revision SET changed_at = @at WHERE work_item_id = @id AND rev = 1",
                new { id, at });
        }
    }

    public async Task MoveAsync(Guid taskId, int rev, DateTimeOffset at, string stateName)
    {
        var state = Project.State(WorkItemTypeId.Task, stateName);
        await new RevisionBuilder(taskId).WithRev(rev).WithChangedAt(at).WithChangedBy(Joel)
            .WithChanges($$"""[{"field":"state","from":null,"to":"{{state}}"}]""").InsertAsync(Connection);
        await Connection.ExecuteAsync("UPDATE work_item SET state_id = @state, revision = @rev WHERE id = @taskId", new { taskId, state, rev });
    }

    public async Task LinkAsync(Guid itemId, string url, string title)
        => await Connection.ExecuteAsync(
            "INSERT INTO work_item_link (id, source_id, link_type, url, title) VALUES (@id, @itemId, 'url', @url, @title)",
            new { id = Guid.NewGuid(), itemId, url, title });

    public async Task AttachmentAsync(Guid itemId, string name)
        => await Connection.ExecuteAsync(
            "INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref) VALUES (@id, @itemId, @name, 'image/png', 1, @ref)",
            new { id = Guid.NewGuid(), itemId, name, @ref = $"test/{Guid.NewGuid()}" });

    // An analysis of a sprint or of a Feature.
    public async Task<Guid> AnalysisAsync(DateTimeOffset at, Guid? sprintId = null, Guid? featureId = null, bool archived = false)
    {
        var id = Guid.NewGuid();
        await Connection.ExecuteAsync(
            """
            INSERT INTO retro_analysis (id, project_id, scope_kind, sprint_id, feature_id, created_by_user_id, agent_name, embedding_model, report_markdown, created_at, archived_at)
            VALUES (@id, @project, @kind, @sprintId, @featureId, @Joel, 'Test agent', 'test-model', 'Test analysis.', @at, CASE WHEN @archived THEN @at END)
            """,
            new { id, project = Project.Id, kind = featureId is null ? "sprint" : "feature", sprintId, featureId, Joel, at, archived });
        return id;
    }

    public async Task DelayAsync(Guid analysisId, Guid featureId, string kind, string? cause, string? change, Guid? action = null)
        => await Connection.ExecuteAsync(
            """
            INSERT INTO retro_analysis_delay (id, analysis_id, feature_id, kind, hours, share_of_build, label, cause, proposed_change, action_work_item_id)
            VALUES (@id, @analysisId, @featureId, @kind, 30, 0.3, '1.3 days', @cause, @change, @action)
            """,
            new { id = Guid.NewGuid(), analysisId, featureId, kind, cause, change, action });
}
