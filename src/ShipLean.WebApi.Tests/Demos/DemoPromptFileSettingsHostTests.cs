using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.Demos.Prompt;
using ShipLean.LocalEnvironment.Database;
using ShipLean.LocalEnvironment.Hosting;

namespace ShipLean.WebApi.Tests.Demos;

// The setting through a real host: AppHost applies its settings after the modules register, so only a read at resolve time sees them.
[TestFixture]
public class DemoPromptFileSettingsHostTests
{
    private ClonedDatabase _database = null!;

    [OneTimeSetUp]
    public async Task CloneDatabase() => _database = await ShipLeanDatabase.CloneSeedAsync();

    [OneTimeTearDown]
    public async Task DropDatabase() => await _database.DisposeAsync();

    [Test]
    public async Task Start_WhenTheSettingIsUnset_ShouldNotUseTheTool()
    {
        await using var host = AppHost.Start(new AppHostOptions { ConnectionString = _database.ConnectionString });

        host.Services.GetRequiredService<DemoPromptFileSettings>().UseTool.ShouldBeFalse();
    }

    [Test]
    public async Task Start_WhenTheSettingIsTrue_ShouldUseTheTool()
    {
        var settings = new Dictionary<string, string?> { [DemoPromptFileSettings.ConfigKey] = "true" };

        await using var host = AppHost.Start(new AppHostOptions { ConnectionString = _database.ConnectionString, Settings = settings });

        host.Services.GetRequiredService<DemoPromptFileSettings>().UseTool.ShouldBeTrue();
    }

    [Test]
    public async Task Start_WhenTheSettingIsBad_ShouldFailNamingIt()
    {
        var settings = new Dictionary<string, string?> { [DemoPromptFileSettings.ConfigKey] = "yes" };

        var error = await Should.ThrowAsync<Exception>(() => Task.Run(() => AppHost.Start(new AppHostOptions { ConnectionString = _database.ConnectionString, Settings = settings })));

        error.ToString().ShouldContain("SHIPLEAN_DEMO_PROMPT_FILE_TOOL");
    }
}
