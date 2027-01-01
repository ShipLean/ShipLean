using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ShipLean.Application.Features.Findings;
using ShipLean.Contracts;
using ShipLean.Contracts.Findings;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Findings.Intake;

// IFindingsIntake called straight from the host's services, over projects each test arranges for itself.
public abstract class IntakeFixture : ApiFixture
{
    protected const string Origin = "https://notes.example.com";

    // 1 January 2027 on the sender's clock, which the intake only compares with itself.
    protected const long Sent = 1798695670100;

    protected static readonly FindingsSender Browser = new(Origin, null, null);

    // The intake's own clock, which moves only when a test moves it. The rest of the host keeps the real one. It starts on a
    // whole second, so that the database's microseconds hold it exactly.
    protected FakeTimeProvider Clock { get; } = new(DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds()));

    protected override Action<IServiceCollection>? ConfigureTestServices
        => services => services.Replace(ServiceDescriptor.Singleton<IFindingsIntake>(
            provider => new FindingsIntake(provider.GetRequiredService<NpgsqlDataSource>(), Clock)));

    protected IFindingsIntake Intake => Host.Services.GetRequiredService<IFindingsIntake>();

    // A project with Findings on, under an app name no other test uses unless it gives one.
    protected async Task<(Guid Id, string App)> ArrangeAsync(string? app = null, bool enabled = true)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        var name = app ?? $"App {project.Key}";
        await ProjectFindings.SetEnabledAsync(connection, project.Id, name, enabled);
        return (project.Id, name);
    }

    protected static FindingsEventDto Event(string name = "note.created", string? installation = null)
        => new(name, null, null, Sent - 3000, installation, null, null, null, null);

    protected static FindingsBatchDto Web(string app, params FindingsEventDto?[] events) => new(app, "js/0.1.0", null, Sent, events);

    protected static FindingsBatchDto Mcp(string app, params FindingsEventDto?[] events) => new(app, "mcp-dotnet/0.1.0", null, Sent, events);

    protected static Dictionary<string, JsonElement> Tags(string json)
        => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!;

    protected Task<FindingsIntakeResult> StoreAsync(FindingsBatchDto batch, FindingsSender? sender = null, CancellationToken cancellationToken = default)
        => Intake.StoreAsync(batch, sender ?? Browser, cancellationToken);

    // table is one of the three the intake writes.
    protected async Task<long> CountAsync(string table, Guid projectId)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.ExecuteScalarAsync<long>($"SELECT count(*) FROM {table} WHERE project_id = @projectId", new { projectId });
    }

    // Returns once this many of the intake's statements wait for a lock. It asks again and again rather than sleeping.
    protected async Task WaitForBlockedAsync(long statements, CancellationToken cancellationToken)
    {
        await using var connection = await OpenDatabaseAsync();
        var waiting = new CommandDefinition(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE '%finding%'",
            cancellationToken: cancellationToken);
        while (await connection.ExecuteScalarAsync<long>(waiting) != statements)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }
    }
}
