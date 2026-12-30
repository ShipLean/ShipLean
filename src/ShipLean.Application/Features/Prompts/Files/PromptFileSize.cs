using System.Globalization;

namespace ShipLean.Application.Features.Prompts.Files;

// How a file's size reads: "0.4 KB", "12.3 KB", "64 KB".
public static class PromptFileSize
{
    public static string Label(int bytes)
        => string.Create(CultureInfo.InvariantCulture, $"{Math.Round(bytes / 1024.0, 1, MidpointRounding.AwayFromZero):0.#} KB");
}
