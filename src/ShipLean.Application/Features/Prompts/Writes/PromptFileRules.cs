using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;

namespace ShipLean.Application.Features.Prompts.Writes;

// C1's rules for the files of a prompt, with the messages the editor shows, and C2's stored shape, [{"name","text"}].
public static partial class PromptFileRules
{
    // The list with \n line ends. A refused file is named by its place in the list that was sent.
    public static IReadOnlyList<PromptFile> Check(IReadOnlyList<PromptFile> files)
    {
        var rules = PromptTextRules.Rules;
        if (files.Count > rules.MaxFiles)
        {
            throw ApiException.Validation($"A prompt has at most {rules.MaxFiles} files.", "files");
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var checkedFiles = new List<PromptFile>(files.Count);
        for (var index = 0; index < files.Count; index++)
        {
            var name = files[index]?.Name ?? string.Empty;
            var text = PromptTextRules.Normalised(files[index]?.Text ?? string.Empty);
            var error = NameError(name) ?? (names.Add(name) ? TextError(name, text) : $"There is already a file called {name}.");
            if (error is not null)
            {
                throw ApiException.Validation(error, $"files[{index}]");
            }

            checkedFiles.Add(new PromptFile(name, text));
        }

        return checkedFiles;
    }

    // A built-in's files as they are compared and stored.
    public static IReadOnlyList<PromptFile> Normalised(IReadOnlyList<PromptFile> files)
        => [.. files.Select(file => file with { Text = PromptTextRules.Normalised(file.Text) })];

    public static string ToJson(IReadOnlyList<PromptFile> files) => JsonSerializer.Serialize(files, JsonSerializerOptions.Web);

    public static IReadOnlyList<PromptFile> FromJson(string json) => JsonSerializer.Deserialize<List<PromptFile>>(json, JsonSerializerOptions.Web) ?? [];

    private static string? NameError(string name)
    {
        if (name.Length == 0)
        {
            return "A file needs a name, such as stage.py.";
        }

        var max = PromptTextRules.Rules.MaxFileNameLength;
        if (name.Length > max)
        {
            return $"{name}: a file name is at most {max} characters.";
        }

        return Name().IsMatch(name) ? null : $"{name}: use letters, digits, dots, dashes and underscores, with an extension, such as stage.py.";
    }

    private static string? TextError(string name, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return $"{name} can't be empty.";
        }

        var maxBytes = PromptTextRules.Rules.MaxFileBytes;
        if (Encoding.UTF8.GetByteCount(text) > maxBytes)
        {
            return $"{name} is at most {maxBytes / 1024} KB.";
        }

        if (text.Contains('\0', StringComparison.Ordinal))
        {
            return $"{name} can't contain a NUL character.";
        }

        return name.EndsWith(".md", StringComparison.OrdinalIgnoreCase) && PromptTextRules.SectionError(text) is { } section
            ? $"{name}: {section}"
            : null;
    }

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]*\.[A-Za-z0-9]+\z")]
    private static partial Regex Name();
}
