using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.Findings;
using ShipLean.Application.Identity;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Findings;
using ShipLean.Contracts.Findings.Report;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.WorkItems.Store;

namespace ShipLean.WebApi.Tests.Findings.Report;

// IFindingsReport refuses by itself. Through the tool the project resolver refuses a non-member first.
[TestFixture]
public class FindingsReportReaderTests : ApiFixture
{
    private FindingsReportReader ReaderFor(Guid userId)
    {
        var services = Host.Services;
        var dataSource = services.GetRequiredService<NpgsqlDataSource>();
        var access = new ProjectAccess(dataSource, new FixedCurrentUser(userId), services.GetRequiredService<UserSessions>());
        return new FindingsReportReader(access, services.GetRequiredService<IFindingsGate>(), dataSource, TimeProvider.System);
    }

    [Test]
    public async Task FindingsReport_WhenTheCallerIsNotAMember_ShouldBeNotFoundBeforeTheSwitch()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Member));
        await ProjectFindings.SetEnabledAsync(connection, project.Id, $"App {project.Key}", enabled: false);
        var member = await Should.ThrowAsync<ApiException>(() => ReaderFor(SeedIds.Users.Joel).GetAsync(project.Id, new FindingsReportQuery(), default));
        member.Code.ShouldBe(ApiErrorCodes.FindingsDisabled);

        var refused = await Should.ThrowAsync<ApiException>(() => ReaderFor(SeedIds.Users.Priya).GetAsync(project.Id, new FindingsReportQuery(), default));

        refused.Code.ShouldBe(ApiErrorCodes.NotFound);
    }
}
