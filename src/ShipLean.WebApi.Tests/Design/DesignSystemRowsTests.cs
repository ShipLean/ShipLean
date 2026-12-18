using Dapper;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.Application.Features.Design;
using ShipLean.Contracts;
using ShipLean.Contracts.Design;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Design;

// design_system over a clone of the seed: claims are leases, so two callers never get the same project.
[TestFixture]
public class DesignSystemRowsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    private ClonedDatabase _database = null!;
    private NpgsqlDataSource _dataSource = null!;
    private DesignSystemRows _rows = null!;

    [OneTimeSetUp]
    public async Task CloneDatabase()
    {
        DapperTypeHandlers.Register();
        _database = await ShipLeanDatabase.CloneSeedAsync();
        _dataSource = NpgsqlDataSource.Create(DatabaseServices.PinUtc(_database.ConnectionString));
        _rows = new DesignSystemRows(_dataSource);
    }

    [OneTimeTearDown]
    public async Task DropDatabase()
    {
        await _dataSource.DisposeAsync();
        await _database.DisposeAsync();
    }

    private Task<Guid> ProjectAsync(bool designOn = true, string? repoUrl = "https://github.com/acme/aurora", string? branch = null)
        => ProjectAsync(_database, designOn, repoUrl, branch);

    private static async Task<Guid> ProjectAsync(ClonedDatabase database, bool designOn = true, string? repoUrl = "https://github.com/acme/aurora", string? branch = null)
    {
        await using var connection = await database.OpenAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        await ProjectDesign.SetEnabledAsync(connection, project.Id, designOn);
        await connection.ExecuteAsync("UPDATE project SET repo_url = @repoUrl, repo_base_branch = @branch WHERE id = @id", new { id = project.Id, repoUrl, branch });
        return project.Id;
    }

    private static DesignSystemRow Row(
        Guid projectId, DateTimeOffset? nextReadAt, DateTimeOffset? leaseUntil = null, DesignReading? reading = null, string repoUrl = "https://github.com/acme/aurora")
        => new(projectId, repoUrl, "main", reading is null ? DesignSystemStatus.Unreadable : DesignSystemStatus.Ok, null, null, "abc", reading is null ? null : "abc",
            Now.AddHours(-1), Now.AddMinutes(-10), reading, reading is null ? null : 1, nextReadAt, leaseUntil);

    [Test]
    public async Task ClaimDue_WhenTwoCallersRace_ShouldClaimAProjectOnce()
    {
        var project = await ProjectAsync();

        var claims = await Task.WhenAll(_rows.ClaimDueAsync(Now, Lease, 100), _rows.ClaimDueAsync(Now, Lease, 100));

        claims.SelectMany(ids => ids).Count(id => id == project).ShouldBe(1);
    }

    [Test]
    public async Task ClaimDue_WhenClaimed_ShouldLeaseTheNewRowAndMarkItNeverRead()
    {
        var project = await ProjectAsync();

        await _rows.ClaimDueAsync(Now, Lease, 100);

        var row = await _rows.GetAsync(project);
        (row!.LeaseUntil, row.ReadAt, row.RepoUrl, row.Branch).ShouldBe((Now + Lease, null, "https://github.com/acme/aurora", "main"));
    }

    [Test]
    public async Task ClaimDue_WhenDesignIsOffOrNoRepository_ShouldSkipTheProject()
    {
        var off = await ProjectAsync(designOn: false);
        var noRepo = await ProjectAsync(repoUrl: null);

        var ids = await _rows.ClaimDueAsync(Now, Lease, 100);

        ids.ShouldNotContain(off);
        ids.ShouldNotContain(noRepo);
    }

    [Test]
    public async Task ClaimDue_WhenLeaseIsLive_ShouldSkipTheProject()
    {
        var project = await ProjectAsync();
        await _rows.SaveAsync(Row(project, Now.AddMinutes(-1), Now.AddMinutes(2)));

        var ids = await _rows.ClaimDueAsync(Now, Lease, 100);

        ids.ShouldNotContain(project);
    }

    // A clone of its own: the order is next_read_at NULLS FIRST, then id, so rows other tests leave behind could decide a batch of 1.
    [Test]
    public async Task ClaimDue_WhenARowForAnotherRepositoryIsLeased_ShouldNotSpendTheBatchOnIt()
    {
        await using var database = await ShipLeanDatabase.CloneSeedAsync();
        await using var dataSource = NpgsqlDataSource.Create(DatabaseServices.PinUtc(database.ConnectionString));
        var rows = new DesignSystemRows(dataSource);
        var first = await ProjectAsync(database);
        var second = await ProjectAsync(database);
        var (leased, other) = first.CompareTo(second) < 0 ? (first, second) : (second, first);
        await using (var connection = await database.OpenAsync())
        {
            await connection.ExecuteAsync("UPDATE project SET design_enabled = false WHERE id NOT IN (@leased, @other)", new { leased, other });
        }

        // The leased row sorts first (NULL next_read_at, lower id); it is for another repository, but its lease is live.
        await rows.SaveAsync(Row(leased, null, Now.AddMinutes(2), repoUrl: "https://github.com/acme/elsewhere"));

        var ids = await rows.ClaimDueAsync(Now, Lease, 1);

        ids.ShouldBe([other]);
    }

    [Test]
    public async Task ClaimDue_WhenTheBranchIsBlankAndTheMainRowIsFresh_ShouldNotBeDue()
    {
        var project = await ProjectAsync(branch: "  ");
        await _rows.SaveAsync(Row(project, Now.AddMinutes(30)));

        var ids = await _rows.ClaimDueAsync(Now, Lease, 100);

        ids.ShouldNotContain(project);
    }

    [Test]
    public async Task TryClaim_WhenTheBranchIsBlank_ShouldStartTheRowOnMain()
    {
        var project = await ProjectAsync(branch: "");

        var claimed = await _rows.TryClaimAsync(project, Now, Lease);

        (claimed, (await _rows.GetAsync(project))!.Branch).ShouldBe((true, "main"));
    }

    [Test]
    public async Task ClaimDue_WhenNotDueYet_ShouldSkipTheProjectAndWhenDueClaimIt()
    {
        var project = await ProjectAsync();
        await _rows.SaveAsync(Row(project, Now.AddMinutes(3)));

        var early = await _rows.ClaimDueAsync(Now, Lease, 100);
        var due = await _rows.ClaimDueAsync(Now.AddMinutes(4), Lease, 100);

        (early.Contains(project), due.Contains(project)).ShouldBe((false, true));
    }

    [Test]
    public async Task TryClaim_WhenAnotherHoldsTheLease_ShouldBeFalseUntilItEnds()
    {
        var project = await ProjectAsync();

        var first = await _rows.TryClaimAsync(project, Now, Lease);
        var second = await _rows.TryClaimAsync(project, Now.AddMinutes(1), Lease);
        var afterLease = await _rows.TryClaimAsync(project, Now.AddMinutes(6), Lease);

        (first, second, afterLease).ShouldBe((true, false, true));
    }

    [Test]
    public async Task Save_WhenAReadingIsGiven_ShouldRoundTripIt()
    {
        var project = await ProjectAsync();
        var reading = new DesignReading(
            "Aurora", "Calm", 2, 3, [new DesignRoleDto("background", "The page", false, "--bg", "#fff", "#000", true, null, null, null, null, null, null)],
            new DesignScalesDto([new DesignScaleTokenDto("--t", "13px", 13m)], [], [], []), "Inter", null, [new DesignLogoDto("mark", "design/logo/mark.svg", null)],
            [new DesignCheckResult("1.1", DesignCheckState.Pass, "ok"), new DesignCheckResult("3.3", DesignCheckState.NotReported, "")], "design/tokens.css", ":root {}", "design/README.md", "# Aurora", ["design/screens"]);
        var row = Row(project, Now.AddMinutes(10), reading: reading);

        await _rows.SaveAsync(row);
        var saved = await _rows.GetAsync(project);

        saved.ShouldNotBeNull();
        saved.Reading.ShouldBe(reading, new ReadingComparer());
        (saved.Status, saved.Sha, saved.CommittedAt, saved.ReadAt, saved.RulesVersion, saved.NextReadAt).ShouldBe((row.Status, "abc", row.CommittedAt, row.ReadAt, 1, row.NextReadAt));
    }

    [Test]
    public async Task Save_WhenOkHasNoReading_ShouldBeRefusedByTheTable()
    {
        var project = await ProjectAsync();

        var save = () => _rows.SaveAsync(Row(project, null) with { Status = DesignSystemStatus.Ok });

        await save.ShouldThrowAsync<PostgresException>();
    }

    [Test]
    public async Task Save_WhenTheStatusIsAnAnswer_ShouldBeRefused()
    {
        var project = await ProjectAsync();

        var save = () => _rows.SaveAsync(Row(project, null) with { Status = DesignSystemStatus.NotRead });

        await save.ShouldThrowAsync<ArgumentException>();
    }

    // Records hold lists by reference, so compare the JSON the table stores.
    private sealed class ReadingComparer : IEqualityComparer<DesignReading?>
    {
        public bool Equals(DesignReading? x, DesignReading? y) => System.Text.Json.JsonSerializer.Serialize(x) == System.Text.Json.JsonSerializer.Serialize(y);

        public int GetHashCode(DesignReading? obj) => System.Text.Json.JsonSerializer.Serialize(obj).GetHashCode(StringComparison.Ordinal);
    }
}
