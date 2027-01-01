using Microsoft.Extensions.DependencyInjection;

namespace ShipLean.WebApi.Tests.Findings.View;

// Events exactly on the edges of the two periods, so the app's clock stands still.
[TestFixture]
public class FindingsViewEdgeTests : FindingsViewFixture
{
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds());

    // Postgres keeps microseconds.
    private static readonly TimeSpan Tick = TimeSpan.FromMicroseconds(1);

    protected override Action<IServiceCollection>? ConfigureTestServices
        => services => services.AddSingleton<TimeProvider>(new StoppedClock(Now));

    [Test]
    public async Task FindingsView_WhenAnEventIsOnTheEdgeOfAPeriod_ShouldCountItOnce()
    {
        await using var project = await ArrangeAsync();
        var rows = project.Rows;
        await rows.AddAsync("at.now", Now, people: 1, firstPerson: 3);
        await rows.AddAsync("after.now", Now + Tick);
        await rows.AddAsync("at.28", Now.AddDays(-28), people: 1, firstPerson: 1);
        await rows.AddAsync("before.28", Now.AddDays(-28) - Tick, people: 1, firstPerson: 2);
        await rows.AddAsync("tool.at.28", Now.AddDays(-28), source: "mcp", people: 1, firstPerson: 5, agent: "Cursor");
        await rows.AddAsync("tool.before.28", Now.AddDays(-28) - Tick, source: "mcp", people: 1, firstPerson: 6, agent: "Claude Code");
        await rows.AddAsync("at.56", Now.AddDays(-56), people: 1, firstPerson: 4);
        await rows.AddAsync("before.56", Now.AddDays(-56) - Tick);
        await rows.AddInstallationAsync("week.example.com", Now.AddDays(-7));
        await rows.AddInstallationAsync("new.example.com", Now.AddDays(-7) + Tick);
        await rows.AddAsync("installed", Now, installation: "week.example.com");
        await rows.AddAsync("installed", Now, installation: "new.example.com");

        var view = await ViewAsync(project);

        view.Names.Select(name => (name.Name, name.UsesLabel, name.UsesBeforeLabel)).ShouldBe(
            [
                ("installed", "2", "0"), ("at.28", "1", "0"), ("at.now", "1", "0"), ("tool.at.28", "1", "0"),
                ("at.56", "0", "1"), ("before.28", "0", "1"), ("tool.before.28", "0", "1"),
            ]);
        view.ActivePeopleLabel.ShouldBe("3 active people");
        view.Agents.ShouldNotBeNull().Rows.Select(agent => (agent.Name, agent.Label)).ShouldBe([("Cursor", "1 (100%)")]);
        view.Installations.Single(installation => installation.Name == "week.example.com").Label.ShouldBe("week.example.com");
        view.Installations.Single(installation => installation.Name == "new.example.com").Label.ShouldBe("new.example.com, new this week");
    }

    private sealed class StoppedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
