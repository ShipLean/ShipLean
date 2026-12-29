using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.AgentDispatch.Rendering;
using ShipLean.Application.Features.WorkItems.Reads.Estimates;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;

namespace ShipLean.WebApi.Tests.AgentDispatch;

// Loading a session's context with a pool of one connection: the estimate is asked for only after the loader's own is released (SHIP-177).
[TestFixture]
public class AgentContextOneConnectionTests
{
    [TestCase("points", null)]
    [TestCase("tokens", "60k")]
    public async Task Load_WhenPoolHasOneConnection_ShouldAnswer(string unit, string? estimate)
    {
        DapperTypeHandlers.Register();
        await using var database = await ShipLeanDatabase.CloneSeedAsync();
        var single = new NpgsqlConnectionStringBuilder(DatabaseServices.PinUtc(database.ConnectionString)) { MaxPoolSize = 1, Timeout = 2 };
        await using var source = NpgsqlDataSource.Create(single.ConnectionString);
        await using var connection = await database.OpenAsync();
        var item = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("story").InsertAsync(connection);
        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = 60000 WHERE id = @item", new { item });
        await connection.ExecuteAsync("UPDATE project SET estimate_unit = @unit WHERE id = @id", new { unit, id = SeedIds.Projects.Ship });
        var loader = new AgentContextLoader(source, scopes: new Scopes(new TokenEstimates(source)));

        var input = await loader.LoadAsync(
            item, Guid.CreateVersion7(), DateTimeOffset.UnixEpoch, Guid.CreateVersion7(), SeedIds.Users.Joel,
            new AgentRepositoryInput("https://example.com/repo", "main"), null, CancellationToken.None);

        input.RequiredItem.Estimate.ShouldBe(estimate);
    }

    // One scope that is its own provider: all the loader asks a scope for is the estimates.
    private sealed class Scopes(ITokenEstimates estimates) : IServiceScopeFactory, IServiceScope, IServiceProvider
    {
        public IServiceScope CreateScope() => this;

        public IServiceProvider ServiceProvider => this;

        public object? GetService(Type serviceType) => serviceType == typeof(ITokenEstimates) ? estimates : null;

        public void Dispose()
        {
        }
    }
}
