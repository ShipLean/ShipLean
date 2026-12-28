using Dapper;
using Npgsql;
using ShipLean.LocalEnvironment.Database;

namespace ShipLean.WebApi.Tests.ProjectSettings.Api;

// The keys ArrangedProject gives the projects of a test: drawn ones never repeat in a run, and a test can choose its own.
[TestFixture]
public class ArrangedProjectTests
{
    private ClonedDatabase _database = null!;

    [OneTimeSetUp]
    public async Task CloneDatabase() => _database = await ShipLeanDatabase.CloneSeedAsync();

    [OneTimeTearDown]
    public async Task DropDatabase() => await _database.DisposeAsync();

    [Test]
    public async Task CreateAsync_WhenTwoProjectsAreArranged_ShouldGiveThemDifferentKeys()
    {
        await using var connection = await _database.OpenAsync();

        var first = await ArrangedProject.CreateAsync(connection);
        var second = await ArrangedProject.CreateAsync(connection);

        first.Key.ShouldNotBe(second.Key);
        (await StoredKeyAsync(connection, first)).ShouldBe(first.Key);
        (await StoredKeyAsync(connection, second)).ShouldBe(second.Key);
    }

    [Test]
    public async Task CreateAsync_WhenTheTestChoosesTheKeys_ShouldStoreThem()
    {
        await using var connection = await _database.OpenAsync();

        var points = await ArrangedProject.CreateAsync(connection, "PTS");
        var backlog = await ArrangedProject.CreateAsync(connection, "BKLG");

        (points.Key, backlog.Key).ShouldBe(("PTS", "BKLG"));
        (await StoredKeyAsync(connection, points)).ShouldBe("PTS");
        (await StoredKeyAsync(connection, backlog)).ShouldBe("BKLG");
    }

    [Test]
    public async Task CreateAsync_WhenTheChosenKeyCouldBeDrawn_ShouldRefuseIt()
    {
        await using var connection = await _database.OpenAsync();

        await Should.ThrowAsync<ArgumentException>(() => ArrangedProject.CreateAsync(connection, "QAAA"));
    }

    [Test]
    public void KeyOf_ForEveryNumber_ShouldGiveAValidKeyOnce()
    {
        var keys = Enumerable.Range(0, ArrangedProject.KeyCount).Select(ArrangedProject.KeyOf).ToList();

        keys.Distinct().Count().ShouldBe(ArrangedProject.KeyCount);
        keys.ShouldAllBe(key => key.Length == 4 && key[0] == 'Q' && key.All(char.IsAsciiLetterUpper));
    }

    [Test]
    public void KeyOf_WhenEveryKeyIsUsed_ShouldThrow()
    {
        Should.Throw<InvalidOperationException>(() => ArrangedProject.KeyOf(ArrangedProject.KeyCount));
    }

    private static Task<string> StoredKeyAsync(NpgsqlConnection connection, ArrangedProject project)
        => connection.QuerySingleAsync<string>("SELECT key FROM project WHERE id = @id", new { id = project.Id });
}
