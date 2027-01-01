using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.Core;

namespace ShipLean.Application.Features.Design;

// Reads Design › Mock-ups by SQL. Live files only (archived_at IS NULL); Features in every state, Removed included (labelled Dropped).
// Work items have no hidden or BAU flag in this schema, so every Feature of the project is read, as RetroFeaturesReader does.
public sealed class DesignMockupReads(
    NpgsqlDataSource dataSource, IDesignGate gate, IDesignAnswerReads answers, TimeProvider clock, IViewerZone viewerZone, IFeatureDemoStates demos) : IDesignMockupReads
{
    private const int ListScreens = 8;

    private const string MarkedFilesSql =
        """
        SELECT w.id AS featureId, w.key, w.title, w.number, st.id AS stateId, st.name AS stateName, st.category AS stateCategory,
               a.id AS fileId, a.name AS fileName, a.content_type AS contentType, a.size_bytes AS sizeBytes, a.created_at AS createdAtUtc,
               (a.design AND p.design_review_enabled) AS design, a.screen_mockup AS screenMockup,
               (SELECT count(*) FROM attachment v WHERE v.work_item_id = w.id AND v.name = a.name AND (v.created_at, v.id) <= (a.created_at, a.id))::int AS version,
               (SELECT count(*) FROM attachment v WHERE v.work_item_id = w.id AND v.name = a.name)::int AS versions,
               coalesce(a.agent_name, u.name) AS uploadedBy,
               CASE WHEN a.design AND p.design_review_enabled
                    THEN (SELECT count(*) FROM design_comment c
                          WHERE c.work_item_id = w.id AND c.design_name = a.name AND c.parent_id IS NULL AND c.resolved_at IS NULL AND c.archived_at IS NULL)::int
                    ELSE 0 END AS openComments
        FROM work_item w
        JOIN project p ON p.id = w.project_id
        JOIN state st ON st.id = w.state_id
        JOIN attachment a ON a.work_item_id = w.id AND (a.screen_mockup OR (a.design AND p.design_review_enabled)) AND a.archived_at IS NULL
        LEFT JOIN app_user u ON u.id = a.uploaded_by
        WHERE w.project_id = @projectId AND w.type = 'feature' AND (@itemKey::text IS NULL OR w.key = @itemKey)
        ORDER BY a.created_at, a.name, a.id
        """;

    private const string FeatureSql =
        "SELECT w.id, w.key, w.title, st.id AS stateId, st.name AS stateName, st.category AS stateCategory FROM work_item w JOIN state st ON st.id = w.state_id WHERE w.project_id = @projectId AND w.type = 'feature' AND w.key = @itemKey";

    private const string UnmarkedSql =
        """
        SELECT w.id AS featureId, w.key, w.title, a.name AS fileName, a.content_type AS contentType
        FROM work_item w
        JOIN project p ON p.id = w.project_id
        JOIN attachment a ON a.work_item_id = w.id AND NOT a.screen_mockup AND a.archived_at IS NULL
                         AND NOT (a.design AND p.design_review_enabled AND p.design_enabled)
        WHERE w.project_id = @projectId AND w.type = 'feature' AND (@itemKey::text IS NULL OR w.key = @itemKey)
        ORDER BY w.number, a.created_at, a.name, a.id
        """;

    public async Task<DesignMockupsDto> ListAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        var rows = await MarkedAsync(projectId, null, cancellationToken);
        var now = clock.GetUtcNow();
        var reviewOn = await ReviewOnAsync(projectId, cancellationToken);
        var toAnswer = new Dictionary<(Guid, string), int>();
        foreach (var design in rows.Where(r => IsPage(r) && r.Design))
        {
            toAnswer[(design.FeatureId, design.FileName)] = await ToAnswerAsync(design.FeatureId, design.FileName, cancellationToken);
        }

        var links = await demos.LinksAsync([.. rows.Select(r => r.FeatureId).Distinct()], cancellationToken);
        var features = rows.GroupBy(r => r.FeatureId)
            .Select(group => (Label: MockupLabels.Of(group.First().Category), Newest: group.Max(r => r.CreatedAt), Number: group.First().Number, Group: group))
            .OrderBy(f => f.Label).ThenByDescending(f => f.Newest).ThenBy(f => f.Number)
            .Select(f =>
            {
                var first = f.Group.First();
                var screens = Screens(f.Group);
                return new DesignMockupFeatureDto(
                    first.FeatureId, first.Key, first.Title, new StateRef(first.StateId, first.StateName, first.Category), f.Label,
                    screens.Count, f.Group.Count(r => IsPage(r)), DisplayDate.ShortDay(f.Newest, now, viewerZone.Zone), [.. screens.Take(ListScreens)],
                    f.Group.Count(r => IsPage(r) && r.Design),
                    reviewOn ? [.. f.Group.Where(r => IsPage(r) && r.Design).Select(r => new DesignMockupLinkDto(r.FileId, r.FileName, r.OpenComments, toAnswer[(r.FeatureId, r.FileName)]))] : null,
                    links.GetValueOrDefault(first.FeatureId));
            })
            .ToList();
        var counts = new DesignMockupCountsDto(
            features.Count,
            features.Count(f => f.Label == MockupLabel.Proposed), features.Count(f => f.Label == MockupLabel.InProgress),
            features.Count(f => f.Label == MockupLabel.Shipped), features.Count(f => f.Label == MockupLabel.Dropped));
        return new DesignMockupsDto(features, counts);
    }

    public async Task<FeatureMockupsDto> FeatureAsync(Guid projectId, string itemKey, CancellationToken cancellationToken = default)
    {
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var feature = await connection.QuerySingleOrDefaultAsync<FeatureRow>(new CommandDefinition(FeatureSql, new { projectId, itemKey }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("There is no such Feature in this project.");
        var files = (await connection.QueryAsync<MarkedRow>(new CommandDefinition(MarkedFilesSql, new { projectId, itemKey }, cancellationToken: cancellationToken))).ToList();
        var category = Enum.Parse<StateCategory>(feature.StateCategory, ignoreCase: true);
        // A Feature with no marked file is not on Design › Mock-ups, so it gets no link there.
        var links = await demos.LinksAsync(files.Count == 0 ? [] : [feature.Id], cancellationToken);
        return new FeatureMockupsDto(
            feature.Id, feature.Key, feature.Title, new StateRef(feature.StateId, feature.StateName, category), MockupLabels.Of(category),
            await PagesAsync(files, cancellationToken),
            Screens(files),
            files.Count == 0 ? null : DisplayDate.ShortDay(files.Max(f => f.CreatedAt), clock.GetUtcNow(), viewerZone.Zone),
            links.GetValueOrDefault(feature.Id));
    }

    public async Task<IReadOnlyList<UnmarkedMockupFilesDto>> UnmarkedAsync(Guid projectId, string? itemKey = null, CancellationToken cancellationToken = default)
    {
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        if (itemKey is not null
            && await connection.QuerySingleOrDefaultAsync<FeatureRow>(new CommandDefinition(FeatureSql, new { projectId, itemKey }, cancellationToken: cancellationToken)) is null)
        {
            throw ApiException.NotFound("There is no such Feature in this project.");
        }

        var rows = await connection.QueryAsync<UnmarkedRow>(new CommandDefinition(UnmarkedSql, new { projectId, itemKey }, cancellationToken: cancellationToken));
        return [.. rows.Where(r => MockupFiles.CanMark(r.FileName, r.ContentType))
            .GroupBy(r => (r.FeatureId, r.Key, r.Title))
            .Select(g => new UnmarkedMockupFilesDto(g.Key.FeatureId, g.Key.Key, g.Key.Title, [.. g.Select(r => r.FileName)]))];
    }

    private async Task<IReadOnlyList<MarkedRow>> MarkedAsync(Guid projectId, string? itemKey, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return [.. await connection.QueryAsync<MarkedRow>(new CommandDefinition(MarkedFilesSql, new { projectId, itemKey }, cancellationToken: cancellationToken))];
    }

    private async Task<bool> ReviewOnAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition("SELECT design_review_enabled FROM project WHERE id = @projectId", new { projectId }, cancellationToken: cancellationToken));
    }

    private async Task<int> ToAnswerAsync(Guid featureId, string name, CancellationToken cancellationToken)
        => (await answers.AsksAsync(featureId, name, cancellationToken)).Count(a => a.SettledLabel is null);

    private async Task<IReadOnlyList<MockupPageDto>> PagesAsync(IEnumerable<MarkedRow> files, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var pages = new List<MockupPageDto>();
        foreach (var f in files.Where(IsPage))
        {
            var version = f.Design
                ? new DesignVersionDto(f.FileName, f.FileId, f.Version, f.Versions, DisplayDate.Relative(f.CreatedAt, now, viewerZone.Zone), f.UploadedBy)
                : null;
            pages.Add(new MockupPageDto(
                f.FileId, f.FileName, f.SizeBytes, f.Design, f.OpenComments, f.ScreenMockup, version,
                f.Design ? await ToAnswerAsync(f.FeatureId, f.FileName, cancellationToken) : 0));
        }

        return pages;
    }

    private static bool IsPage(MarkedRow file)
        => file.FileName.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || file.FileName.EndsWith(".htm", StringComparison.OrdinalIgnoreCase)
            || file.ContentType.Split(';')[0].Trim().Equals("text/html", StringComparison.OrdinalIgnoreCase);

    private static IReadOnlyList<MockupScreenDto> Screens(IEnumerable<MarkedRow> files)
        => MockupScreens.Pair(files.Where(f => !IsPage(f)).Select(f => new MockupPictureDto(f.FileId, f.FileName, $"/api/attachments/{f.FileId}/content")));

    private sealed record FeatureRow(Guid Id, string Key, string Title, Guid StateId, string StateName, string StateCategory);

    private sealed record UnmarkedRow(Guid FeatureId, string Key, string Title, string FileName, string ContentType);

    private sealed record MarkedRow(
        Guid FeatureId, string Key, string Title, int Number, Guid StateId, string StateName, string StateCategory,
        Guid FileId, string FileName, string ContentType, long SizeBytes, DateTime CreatedAtUtc, bool Design, bool ScreenMockup, int Version, int Versions, string? UploadedBy, int OpenComments)
    {
        public DateTimeOffset CreatedAt => new(DateTime.SpecifyKind(CreatedAtUtc, DateTimeKind.Utc));

        public StateCategory Category => Enum.Parse<StateCategory>(StateCategory, ignoreCase: true);
    }
}
