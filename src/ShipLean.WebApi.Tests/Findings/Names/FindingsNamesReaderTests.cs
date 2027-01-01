using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.Findings;
using ShipLean.Application.Identity;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Findings;
using ShipLean.Contracts.Findings.Names;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.WorkItems.Store;

namespace ShipLean.WebApi.Tests.Findings.Names;

// IFindingsNames, called as the service itself, so that its own checks are what answers.
[TestFixture]
public class FindingsNamesReaderTests : ApiFixture
{
    private FindingsNamesReader ReaderFor(Guid userId)
    {
        var dataSource = Host.Services.GetRequiredService<NpgsqlDataSource>();
        var access = new ProjectAccess(dataSource, new FixedCurrentUser(userId), Host.Services.GetRequiredService<UserSessions>());
        return new FindingsNamesReader(access, Host.Services.GetRequiredService<IFindingsGate>(), dataSource);
    }

    private async Task<Guid> ArrangeAsync(bool enabled, params (string Source, string Name)[] names)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Member));
        await ProjectFindings.SetEnabledAsync(connection, project.Id, $"App {project.Key}", enabled);
        foreach (var (source, name) in names)
        {
            await connection.ExecuteAsync(
                "INSERT INTO finding_name (project_id, source, name, first_at) VALUES (@id, @source, @name, now())",
                new { id = project.Id, source, name });
        }

        return project.Id;
    }

    [Test]
    public async Task FindingsNames_WhenAnotherProjectHasNames_ShouldNotListThem()
    {
        var mine = await ArrangeAsync(enabled: true, ("web", "deck.created"), ("mcp", "create_deck"), ("web", "Deck.opened"));
        await ArrangeAsync(enabled: true, ("web", "note.created"), ("mcp", "create_note"));

        var names = await ReaderFor(SeedIds.Users.Joel).ListAsync(mine, CancellationToken.None);

        names.ShouldBe([new("mcp", "create_deck"), new("web", "Deck.opened"), new("web", "deck.created")]);
    }

    // Findings is off, so a reader that looked at the switch first would answer findings_disabled.
    [Test]
    public async Task FindingsNames_WhenNotAMember_ShouldBeNotFound()
    {
        var project = await ArrangeAsync(enabled: false, ("web", "deck.created"));

        var refused = await Should.ThrowAsync<ApiException>(() => ReaderFor(Guid.NewGuid()).ListAsync(project, CancellationToken.None));

        refused.Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task FindingsNames_WhenFindingsIsOff_ShouldAnswerFindingsDisabled()
    {
        var project = await ArrangeAsync(enabled: false, ("web", "deck.created"));

        var refused = await Should.ThrowAsync<ApiException>(() => ReaderFor(SeedIds.Users.Joel).ListAsync(project, CancellationToken.None));

        refused.Code.ShouldBe(ApiErrorCodes.FindingsDisabled);
    }
}
