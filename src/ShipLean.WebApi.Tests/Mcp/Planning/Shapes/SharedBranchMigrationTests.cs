using Dapper;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;

namespace ShipLean.WebApi.Tests.Mcp.Planning.Shapes;

// The shared branch migration against data from before it: its own database, the column dropped, branch: tags written, the script run again.
[TestFixture]
public class SharedBranchMigrationTests
{
    private const string Script = "202612311500_planning_shared_branch.sql";
    private ClonedDatabase _database = null!;
    private NpgsqlConnection _connection = null!;

    [OneTimeSetUp]
    public async Task SetUp()
    {
        _database = await ShipLeanDatabase.CloneSeedAsync();
        _connection = await _database.OpenAsync();
    }

    [OneTimeTearDown]
    public async Task TearDown()
    {
        await _connection.DisposeAsync();
        await _database.DisposeAsync();
    }

    [Test]
    public async Task Migration_WhenFeaturesHaveBranchTags_ShouldMoveThemToTheColumn()
    {
        var tagged = await InsertAsync("feature", "mcp", "branch:feat/12-board_tags.v2", "slideworks");
        var twice = await InsertAsync("feature", "branch:feat/first", "branch:feat/second");
        var untagged = await InsertAsync("feature", "mcp", "branches", "Branch:feat/x");
        var story = await InsertAsync("story", "branch:feat/story");
        string[] unsafeTags = ["branch:", "branch:has space", "branch:-flag", "branch:a..b", "branch:a//b", "branch:a/.b", "branch:a/", "branch:a.lock", "branch:$(id)", "branch:" + new string('a', 201)];
        var notPlain = await InsertAsync("feature", unsafeTags);
        var before = await _connection.QuerySingleAsync<(int Revision, DateTime ChangedAt)>("SELECT revision, changed_at FROM work_item WHERE id = @tagged", new { tagged });

        await _connection.ExecuteAsync("ALTER TABLE work_item DROP COLUMN shared_branch");
        await _connection.ExecuteAsync(ReadScript());

        (await ReadAsync(tagged)).ShouldBe(("feat/12-board_tags.v2", "mcp|slideworks"));
        (await ReadAsync(twice)).ShouldBe(("feat/first", ""));
        (await ReadAsync(untagged)).ShouldBe((null, "mcp|branches|Branch:feat/x"));
        (await ReadAsync(story)).ShouldBe((null, "branch:feat/story"));
        (await ReadAsync(notPlain)).ShouldBe((null, string.Join('|', unsafeTags)));
        (await _connection.QuerySingleAsync<(int Revision, DateTime ChangedAt)>("SELECT revision, changed_at FROM work_item WHERE id = @tagged", new { tagged })).ShouldBe(before);
    }

    private async Task<Guid> InsertAsync(string type, params string[] tags)
    {
        var id = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType(type).InsertAsync(_connection);
        await _connection.ExecuteAsync("UPDATE work_item SET tags = @tags WHERE id = @id", new { tags, id });
        return id;
    }

    private async Task<(string? Branch, string Tags)> ReadAsync(Guid id)
        => await _connection.QuerySingleAsync<(string?, string)>("SELECT shared_branch, array_to_string(tags, '|') FROM work_item WHERE id = @id", new { id });

    private static string ReadScript()
    {
        var assembly = typeof(DatabaseScripts).Assembly;
        var resource = assembly.GetManifestResourceNames().Single(n => n.EndsWith(Script, StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!);
        return reader.ReadToEnd();
    }
}
