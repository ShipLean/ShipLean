using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Application.Criteria;
using ShipLean.Application.Database;
using ShipLean.Application.Features.Boards.View;
using ShipLean.Contracts.Criteria;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.TestSupport.Contracts.Criteria;
using ShipLean.TestSupport.Contracts.Users;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using Shouldly;

namespace ShipLean.WebApi.Tests.Criteria;

// The real evaluator on the seeded database: each case's item becomes a SHIP work item and the WHERE fragment must agree with
// the case file. One clone for the class, since the cases only add rows.
public sealed class PostgresCriteriaEvaluatorContractTests : CriteriaEvaluatorContract
{
    private readonly SettableCurrentUser _currentUser = new();
    private ClonedDatabase _database = null!;
    private NpgsqlDataSource _dataSource = null!;
    private CriteriaEvaluator _evaluator = null!;

    [OneTimeSetUp]
    public async Task CloneDatabase()
    {
        _database = await ShipLeanDatabase.CloneSeedAsync();
        _dataSource = NpgsqlDataSource.Create(DatabaseServices.PinUtc(_database.ConnectionString));
        _evaluator = new CriteriaEvaluator(_currentUser);
    }

    [OneTimeTearDown]
    public async Task DropDatabase()
    {
        await _dataSource.DisposeAsync();
        await _database.DisposeAsync();
    }

    protected override ICriteriaEvaluator Evaluator => _evaluator;

    protected override IReadOnlySet<CriteriaOp> MatchedOperators { get; } = new HashSet<CriteriaOp>(Enum.GetValues<CriteriaOp>());

    protected override bool SupportsSql => true;

    protected override void ActAs(Guid userId) => _currentUser.Id = userId;

    protected override async Task<bool> MatchesInSqlAsync(CriteriaSql sql, JsonElement item)
    {
        var id = await CriteriaWorkItemRow.InsertAsync(_dataSource, item);
        var parameters = new DynamicParameters();
        parameters.Add("itemId", id);
        foreach (var (name, value) in sql.Parameters)
        {
            parameters.Add(name, value);
        }

        await using var connection = await _dataSource.OpenConnectionAsync();
        return await connection.QuerySingleAsync<bool>($"SELECT EXISTS (SELECT 1 FROM work_item w WHERE w.id = @itemId AND {sql.Where})", parameters);
    }

    [Test]
    public async Task Sql_WhenTwoFragmentsCombined_ShouldRunTogether()
    {
        var priority = new CriteriaJson(CriteriaMatch.All, [new CriteriaClause(FieldIds.Priority, CriteriaOp.Equal, JsonSerializer.SerializeToElement(1))]);
        var tag = new CriteriaJson(CriteriaMatch.All, [new CriteriaClause(FieldIds.Tags, CriteriaOp.Contains, JsonSerializer.SerializeToElement("blocked"))]);
        var id = await CriteriaWorkItemRow.InsertAsync(_dataSource, JsonSerializer.SerializeToElement(new { priority = 1, tags = new[] { "Blocked" } }));
        var first = _evaluator.ToSql(priority, "w");
        var second = _evaluator.ToSql(tag, "w");
        var parameters = new DynamicParameters();
        parameters.Add("itemId", id);
        foreach (var (name, value) in first.Parameters.Concat(second.Parameters))
        {
            parameters.Add(name, value);
        }

        await using var connection = await _dataSource.OpenConnectionAsync();
        var matches = await connection.QuerySingleAsync<bool>($"SELECT EXISTS (SELECT 1 FROM work_item w WHERE w.id = @itemId AND {first.Where} AND {second.Where})", parameters);

        matches.ShouldBeTrue();
    }

    [Test]
    public async Task Sql_WhenFragmentIsNegated_ShouldTreatAnEmptyFieldAsNotMatching()
    {
        var criteria = new CriteriaJson(CriteriaMatch.All, [new CriteriaClause(FieldIds.Severity, CriteriaOp.GreaterThan, JsonSerializer.SerializeToElement(2))]);
        var id = await CriteriaWorkItemRow.InsertAsync(_dataSource, JsonSerializer.SerializeToElement(new { severity = (int?)null }));

        (await RunAsync(id, $"NOT {{0}}", criteria)).ShouldBeTrue();
    }

    [Test]
    public async Task Sql_WhenEpicIsFarAbove_ShouldBeTheNearestEpicAtAnyDepth()
    {
        var epic = SeedWorkItem(92);
        var feature = SeedWorkItem(108);
        var deeperFeature = await CriteriaWorkItemRow.InsertAsync(_dataSource, JsonSerializer.SerializeToElement(new { type = "feature", parent = feature }));
        var deepestFeature = await CriteriaWorkItemRow.InsertAsync(_dataSource, JsonSerializer.SerializeToElement(new { type = "feature", parent = deeperFeature }));
        var story = await CriteriaWorkItemRow.InsertAsync(_dataSource, JsonSerializer.SerializeToElement(new { type = "story", parent = deepestFeature }));
        var underEpic = One(FieldIds.Epic, CriteriaOp.Equal, epic.ToString());

        (await RunAsync(story, "{0}", underEpic)).ShouldBeTrue();
        (await RunAsync(deepestFeature, "{0}", underEpic)).ShouldBeTrue();
        (await RunAsync(deeperFeature, "{0}", underEpic)).ShouldBeTrue();
        (await RunAsync(epic, "{0}", One(FieldIds.Epic, CriteriaOp.IsEmpty, (string?)null))).ShouldBeTrue();
    }

    // The estimate that shows is 60,000 as the item's own or as the sum of two tasks, so both must answer alike.
    [TestCase(CriteriaOp.GreaterThan, "50000", true, false)]
    [TestCase(CriteriaOp.GreaterThan, "60000", false, false)]
    [TestCase(CriteriaOp.LessThan, "70000", true, false)]
    [TestCase(CriteriaOp.Equal, "60000", true, false)]
    [TestCase(CriteriaOp.NotEqual, "60000", false, true)]
    [TestCase(CriteriaOp.In, "[1, 60000]", true, false)]
    [TestCase(CriteriaOp.In, "[1, null]", false, true)]
    [TestCase(CriteriaOp.IsEmpty, "null", false, true)]
    [TestCase(CriteriaOp.IsNotEmpty, "null", true, false)]
    public async Task Filter_WhenOnTheEstimate_ShouldUseTheNumberThatShowsInSqlAndInMemory(CriteriaOp op, string json, bool estimated, bool none)
    {
        var criteria = new CriteriaJson(CriteriaMatch.All, [new CriteriaClause(FieldIds.EstimateTokens, op, JsonDocument.Parse(json).RootElement)]);
        var own = await InsertAsync(new { type = "story", estimateTokens = 60_000 });
        var sum = await StoryOverTasksAsync(30_000, 30_000);
        var nothing = await InsertAsync(new { type = "story" });

        (await RunAsync(own, "{0}", criteria)).ShouldBe(estimated, "own, SQL");
        (await RunAsync(sum, "{0}", criteria)).ShouldBe(estimated, "sum, SQL");
        (await RunAsync(nothing, "{0}", criteria)).ShouldBe(none, "none, SQL");
        InMemory(criteria, new TokenEstimateDto(60_000, null, 60_000, 0, false)).ShouldBe(estimated, "own, in memory");
        InMemory(criteria, new TokenEstimateDto(null, 60_000, 60_000, 0, false)).ShouldBe(estimated, "sum, in memory");
        InMemory(criteria, new TokenEstimateDto(null, null, 0, 0, false)).ShouldBe(none, "none, in memory");
        InMemory(criteria, null).ShouldBe(none, "points project, in memory");
    }

    // BAU and Meeting items have no estimate, so a number stored on one (a type changed later, an import) does not show.
    [TestCase("bau", "proposed")]
    [TestCase("meeting", "completed")]
    public async Task Filter_WhenItemWithoutEstimatesStoresOne_ShouldTreatItAsEmpty(string type, string stateCategory)
    {
        var item = await InsertAsync(new { type, stateCategory, estimateTokens = 60_000 });

        (await RunAsync(item, "{0}", One(FieldIds.EstimateTokens, CriteriaOp.GreaterThan, 50_000))).ShouldBeFalse();
        (await RunAsync(item, "{0}", One(FieldIds.EstimateTokens, CriteriaOp.IsEmpty, (string?)null))).ShouldBeTrue();
    }

    [Test]
    public async Task Filter_WhenOwnEstimateIsUnderTheSum_ShouldUseTheOwn()
    {
        var story = await StoryOverTasksAsync(60_000);
        await using (var connection = await _dataSource.OpenConnectionAsync())
        {
            await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = 10000 WHERE id = @story", new { story });
        }
        var over = One(FieldIds.EstimateTokens, CriteriaOp.GreaterThan, 50_000);

        (await RunAsync(story, "{0}", over)).ShouldBeFalse();
        InMemory(over, new TokenEstimateDto(10_000, 60_000, 10_000, 0, true)).ShouldBeFalse();
    }

    [Test]
    public async Task Filter_WhenOnlyTheSumIsOver100k_ShouldFindTheStory()
    {
        var story = await StoryOverTasksAsync(60_000, 60_000);

        (await RunAsync(story, "{0}", One(FieldIds.EstimateTokens, CriteriaOp.GreaterThan, 100_000))).ShouldBeTrue();
    }

    [Test]
    public async Task Filter_WhenSavedOnPointsInTokenProject_ShouldStillMatchStoredPoints()
    {
        var story = await InsertAsync(new { type = "story", points = 5, estimateTokens = 60_000 });
        var points = One(FieldIds.Points, CriteriaOp.Equal, 5);
        var tokens = One(FieldIds.EstimateTokens, CriteriaOp.Equal, 60_000);
        // The seed project estimates in points: a clause on tokens matches what is stored there too.
        (await RunAsync(story, "{0}", tokens)).ShouldBeTrue();

        await using (var connection = await _database.OpenAsync())
        {
            await ProjectEstimates.UseTokensAsync(connection, SeedIds.Projects.Ship);
        }

        (await RunAsync(story, "{0}", points)).ShouldBeTrue();
    }

    private Task<Guid> InsertAsync(object item) => CriteriaWorkItemRow.InsertAsync(_dataSource, JsonSerializer.SerializeToElement(item));

    private async Task<Guid> StoryOverTasksAsync(params long[] estimates)
    {
        var story = await InsertAsync(new { type = "story" });
        foreach (var estimate in estimates)
        {
            await InsertAsync(new { type = "task", parent = story, estimateTokens = estimate });
        }

        return story;
    }

    // A board card as the lanes and card styles see it, with the estimate its view carries.
    private bool InMemory(CriteriaJson criteria, TokenEstimateDto? tokens)
    {
        var card = new BoardCardRow(
            Guid.NewGuid(), "SHIP-1", "Card", "story", Guid.NewGuid(), "New", "proposed", null, null, null, null, null, null, 2, null,
            null, null, null, null, null, null, Array.Empty<string>(), null, false, null, null, 1,
            DateTimeOffset.UnixEpoch, null, null, DateTimeOffset.UnixEpoch, null, null, DateTimeOffset.UnixEpoch, null, null, null)
        {
            Tokens = tokens,
        };
        return _evaluator.Matches(criteria, new CardFieldValues(card, null));
    }

    private static Guid SeedWorkItem(int number) => new($"00000005-0000-4000-8001-{number:D12}");

    private static CriteriaJson One<T>(string field, CriteriaOp op, T value)
        => new(CriteriaMatch.All, [new CriteriaClause(field, op, JsonSerializer.SerializeToElement(value))]);

    // The fragment runs against one row; `shape` wraps it ("NOT {0}") the way a caller would.
    private async Task<bool> RunAsync(Guid id, string shape, CriteriaJson criteria)
    {
        var sql = _evaluator.ToSql(criteria, "w");
        var parameters = new DynamicParameters();
        parameters.Add("itemId", id);
        foreach (var (name, value) in sql.Parameters)
        {
            parameters.Add(name, value);
        }

        await using var connection = await _dataSource.OpenConnectionAsync();
        return await connection.QuerySingleAsync<bool>($"SELECT EXISTS (SELECT 1 FROM work_item w WHERE w.id = @itemId AND {string.Format(shape, sql.Where)})", parameters);
    }
}
