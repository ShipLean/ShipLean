using Microsoft.Extensions.Hosting;

namespace ShipLean.Application.Features.Demos.Prompt;

// Takes DemoPromptFileSettings at startup, so a bad SHIPLEAN_DEMO_PROMPT_FILE_TOOL fails host start naming it.
public sealed class DemoPromptFileSettingsStartup(DemoPromptFileSettings settings) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = settings;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
