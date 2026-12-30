using Dapper;
using Npgsql;
using ShipLean.Contracts.Prompts;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Prompts;

namespace ShipLean.WebApi.Tests.Prompts;

// C7: the checks and keys the database holds, so no code path can break them. Rows go in by the builders; the refusals are Postgres's.
[TestFixture]
public class PromptsSchemaTests
{
    private FreshDatabase _database = null!;

    [OneTimeSetUp]
    public async Task SetUp() => _database = await FreshDatabase.CreateAsync();

    [OneTimeTearDown]
    public async Task TearDown() => await _database.DisposeAsync();

    [Test]
    public async Task PromptKey_WhenRetroAnalysis_ShouldBeAcceptedInEachPromptTable()
    {
        var versionId = await new PromptVersionBuilder(SeedIds.Projects.Ship, PromptKey.RetroAnalysis).InsertAsync(_database.ConnectionString);
        await new PromptServingBuilder(SeedIds.Projects.Ship, PromptKey.RetroAnalysis).WithVersion(versionId, 1).InsertAsync(_database.ConnectionString);
        await using var connection = await _database.OpenAsync();

        await connection.ExecuteAsync(
            "INSERT INTO project_prompt (project_id, prompt, in_use_version_id, updated_at) VALUES (@project, 'retroAnalysis', @versionId, now())",
            new { project = SeedIds.Projects.Ship, versionId });

        foreach (var table in new[] { "prompt_built_in", "prompt_version", "project_prompt", "prompt_serving" })
        {
            (await connection.QuerySingleAsync<int>($"SELECT count(*)::int FROM {table} WHERE prompt = 'retroAnalysis'")).ShouldBeGreaterThanOrEqualTo(1, table);
        }
    }

    [Test]
    public async Task Files_WhenARowIsFromBeforeTheRelease_ShouldReadAsEmpty()
    {
        await using var connection = await _database.OpenAsync();
        // The columns a release before files wrote: files is left to its default.
        await connection.ExecuteAsync(
            """
            INSERT INTO prompt_built_in (prompt, hash, text, first_seen_at) VALUES ('design', 'old-hash', 'Text.', now());
            INSERT INTO prompt_version (id, project_id, prompt, number, text, base_hash, note, source, created_at)
            VALUES (gen_random_uuid(), @project, 'design', 1, 'Text.', 'old-hash', 'A change.', 'editor', now());
            """,
            new { project = SeedIds.Projects.Ship });

        var files = await connection.QueryAsync<string>(
            """
            SELECT files::text FROM prompt_built_in WHERE hash = 'old-hash'
            UNION ALL SELECT files::text FROM prompt_version WHERE base_hash = 'old-hash'
            """);

        files.ShouldBe(["[]", "[]"]);
    }

    [Test]
    public async Task Files_WhenNotAnArray_ShouldBeRefused()
    {
        await new PromptVersionBuilder(SeedIds.Projects.Ship, PromptKey.CodeReviewer)
            .WithFiles(new PromptFile("a.md", "One.")).InsertAsync(_database.ConnectionString);
        await using var connection = await _database.OpenAsync();
        (await connection.QuerySingleAsync<string>("SELECT files->0->>'name' FROM prompt_version WHERE prompt = 'codeReviewer'")).ShouldBe("a.md");

        var version = await Should.ThrowAsync<PostgresException>(
            () => connection.ExecuteAsync("""UPDATE prompt_version SET files = '{}' WHERE prompt = 'codeReviewer'"""));
        var builtIn = await Should.ThrowAsync<PostgresException>(
            () => connection.ExecuteAsync("""UPDATE prompt_built_in SET files = '"a.md"' WHERE prompt = 'codeReviewer'"""));

        version.ConstraintName.ShouldBe("prompt_version_files_check");
        builtIn.ConstraintName.ShouldBe("prompt_built_in_files_check");
    }

    [Test]
    public async Task SourceCheck_WhenMcp_ShouldAccept()
    {
        var versionId = await new PromptVersionBuilder(SeedIds.Projects.Ship, PromptKey.Lead).WithSource(PromptVersionSource.Mcp).InsertAsync(_database.ConnectionString);
        await using var connection = await _database.OpenAsync();

        (await connection.QuerySingleAsync<string>("SELECT source FROM prompt_version WHERE id = @versionId", new { versionId })).ShouldBe("mcp");
    }

    [Test]
    public async Task SourceCheck_WhenUnknown_ShouldBeRefusedByTheNamedCheck()
    {
        await using var connection = await _database.OpenAsync();

        var thrown = await Should.ThrowAsync<PostgresException>(() => connection.ExecuteAsync(
            """
            INSERT INTO prompt_version (id, project_id, prompt, number, text, base_hash, note, source, created_at)
            VALUES (gen_random_uuid(), @project, 'lead', 99, 'Text.', 'no-such-hash', 'A change.', 'chat', now())
            """,
            new { project = SeedIds.Projects.Ship }));

        thrown.ConstraintName.ShouldBe("prompt_version_source_check");
    }

    [Test]
    public async Task AgentName_WhenSaved_ShouldBeNullable()
    {
        var versionId = await new PromptVersionBuilder(SeedIds.Projects.Ship, PromptKey.Report).InsertAsync(_database.ConnectionString);
        await using var connection = await _database.OpenAsync();

        (await connection.QuerySingleAsync<string?>("SELECT agent_name FROM prompt_version WHERE id = @versionId", new { versionId })).ShouldBeNull();
        await connection.ExecuteAsync("UPDATE prompt_version SET agent_name = 'Claude Code (claude.ai)' WHERE id = @versionId", new { versionId });
        (await connection.QuerySingleAsync<string?>("SELECT agent_name FROM prompt_version WHERE id = @versionId", new { versionId })).ShouldBe("Claude Code (claude.ai)");
    }

    [Test]
    public async Task PromptVersion_WhenOver64KB_ShouldBeRefusedByTheCheck()
    {
        var builder = new PromptVersionBuilder(SeedIds.Projects.Ship, PromptKey.Work).WithText(new string('é', 32_769));

        var thrown = await Should.ThrowAsync<PostgresException>(() => builder.InsertAsync(_database.ConnectionString));

        thrown.ConstraintName.ShouldNotBeNull().ShouldContain("text");
    }

    [Test]
    public async Task ProjectPrompt_WhenInUseVersionIsAnotherProjects_ShouldBeRefused()
    {
        var versionId = await new PromptVersionBuilder(SeedIds.Projects.Ship, PromptKey.Fix).InsertAsync(_database.ConnectionString);
        await using var connection = await _database.OpenAsync();

        var thrown = await Should.ThrowAsync<PostgresException>(() => connection.ExecuteAsync(
            "INSERT INTO project_prompt (project_id, prompt, in_use_version_id, updated_at) VALUES (@project, 'fix', @versionId, now())",
            new { project = SeedIds.Projects.Pay, versionId }));

        thrown.SqlState.ShouldBe(PostgresErrorCodes.ForeignKeyViolation);
    }

    [Test]
    public async Task PromptServing_WhenVersionIsAnotherProjects_ShouldBeRefused()
    {
        var versionId = await new PromptVersionBuilder(SeedIds.Projects.Ship, PromptKey.Retro).InsertAsync(_database.ConnectionString);
        var builder = new PromptServingBuilder(SeedIds.Projects.Pay, PromptKey.Retro).WithVersion(versionId, 1);

        var thrown = await Should.ThrowAsync<PostgresException>(() => builder.InsertAsync(_database.ConnectionString));

        thrown.SqlState.ShouldBe(PostgresErrorCodes.ForeignKeyViolation);
    }

    [Test]
    public async Task PromptServing_WhenAgentUnknown_ShouldBeRefused()
    {
        var builder = new PromptServingBuilder(SeedIds.Projects.Ship, PromptKey.Brief).WithAgent("emacs");

        var thrown = await Should.ThrowAsync<PostgresException>(() => builder.InsertAsync(_database.ConnectionString));

        thrown.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [Test]
    public async Task PromptVersionBuilder_WhenUsed_ShouldMakeTheVersionInUse()
    {
        var versionId = await new PromptVersionBuilder(SeedIds.Projects.Ship, PromptKey.Report).WithText("Mine.").InUse().InsertAsync(_database.ConnectionString);
        await using var connection = await _database.OpenAsync();

        var inUse = await connection.QuerySingleAsync<Guid?>(
            "SELECT in_use_version_id FROM project_prompt WHERE project_id = @project AND prompt = 'report'", new { project = SeedIds.Projects.Ship });

        inUse.ShouldBe(versionId);
    }
}
