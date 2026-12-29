using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using Shouldly;

namespace ShipLean.WebApi.Tests.Database;

// The app's main data source runs with JIT off: compiling a query over work_item_estimates costs more than running it.
public sealed class DataSourceJitTests
{
    private ClonedDatabase _database = null!;

    [OneTimeSetUp]
    public async Task CloneDatabase() => _database = await ShipLeanDatabase.CloneSeedAsync();

    [OneTimeTearDown]
    public async Task DropDatabase() => await _database.DisposeAsync();

    [Test]
    public async Task DataSource_WhenConnectionUsedAgain_ShouldStillHaveJitOff()
    {
        using var host = Host(_database.ConnectionString);
        var dataSource = host.Services.GetRequiredService<NpgsqlDataSource>();

        (await ShowAsync(dataSource, "jit")).ShouldBe("off");
        (await ShowAsync(dataSource, "jit")).ShouldBe("off");
    }

    [Test]
    public async Task DataSource_WhenOperatorSetsOptions_ShouldKeepThemAndLetThemWin()
    {
        var operators = new NpgsqlConnectionStringBuilder(_database.ConnectionString) { Options = "-c statement_timeout=12345 -c jit=on" };
        using var host = Host(operators.ConnectionString);
        var dataSource = host.Services.GetRequiredService<NpgsqlDataSource>();

        (await ShowAsync(dataSource, "statement_timeout")).ShouldBe("12345ms");
        (await ShowAsync(dataSource, "jit")).ShouldBe("on");
    }

    [Test]
    public async Task DataSource_WhenOperatorSetsPgOptions_ShouldLetThemWin()
    {
        using var host = Host(_database.ConnectionString, "-c jit=on");
        var dataSource = host.Services.GetRequiredService<NpgsqlDataSource>();

        (await ShowAsync(dataSource, "jit")).ShouldBe("on");
    }

    // PGOPTIONS is always set here, so that one in the machine's environment can't reach a test.
    private static IHost Host(string connectionString, string pgOptions = "")
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Configuration[DatabaseServices.ConnectionKey] = connectionString;
        builder.Configuration["PGOPTIONS"] = pgOptions;
        new DatabaseServices().AddServices(builder.Services, builder.Configuration);
        return builder.Build();
    }

    private static async Task<string> ShowAsync(NpgsqlDataSource dataSource, string setting)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        return await connection.QuerySingleAsync<string>("SELECT current_setting(@setting)", new { setting });
    }
}
