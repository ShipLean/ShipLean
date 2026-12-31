using Microsoft.Extensions.Configuration;

namespace ShipLean.Application.Features.Demos.Prompt;

// Whether every relay host gives demo sessions the prompt_file tool (C9). While it is off their prompt gets the files' text instead.
public sealed record DemoPromptFileSettings(bool UseTool)
{
    public const string ConfigKey = "SHIPLEAN_DEMO_PROMPT_FILE_TOOL";

    // A missing or empty value is false; anything but true or false is refused, naming the setting.
    public static DemoPromptFileSettings FromConfiguration(IConfiguration configuration)
    {
        var value = configuration[ConfigKey];
        if (string.IsNullOrEmpty(value))
        {
            return new DemoPromptFileSettings(false);
        }

        return bool.TryParse(value, out var useTool)
            ? new DemoPromptFileSettings(useTool)
            : throw new InvalidOperationException($"{ConfigKey} must be true or false, not '{value}'.");
    }
}
