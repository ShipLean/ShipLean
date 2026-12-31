using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ShipLean.Contracts.Prompts;

// How a version is named to an agent (C3): "v4", or "built-in@" and the first 8 characters of the built-in's hash.
// "4" and "built-in" are read too. Version null is a built-in; BuiltIn null then means the caller didn't say which.
public sealed partial record PromptVersionRef
{
    private const string BuiltInName = "built-in";
    private const int HashStartLength = 8;

    private PromptVersionRef(int? version, string? builtIn)
    {
        Version = version;
        BuiltIn = builtIn;
    }

    public int? Version { get; }

    public string? BuiltIn { get; }

    public static PromptVersionRef OfVersion(int number) => new(number, null);

    public static PromptVersionRef OfBuiltIn(string hash) => new(null, hash[..HashStartLength]);

    public static bool TryParse(string? text, [NotNullWhen(true)] out PromptVersionRef? reference)
    {
        reference = null;
        if (text is null)
        {
            return false;
        }

        if (text == BuiltInName)
        {
            reference = new PromptVersionRef(null, null);
        }
        else if (BuiltInForm().Match(text) is { Success: true } builtIn)
        {
            reference = new PromptVersionRef(null, builtIn.Groups[1].Value);
        }
        else if (VersionForm().Match(text) is { Success: true } version
            && int.TryParse(version.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            reference = new PromptVersionRef(number, null);
        }

        return reference is not null;
    }

    public override string ToString()
    {
        if (Version is { } number)
        {
            return string.Create(CultureInfo.InvariantCulture, $"v{number}");
        }

        return BuiltIn is null ? BuiltInName : $"{BuiltInName}@{BuiltIn}";
    }

    [GeneratedRegex(@"^built-in@([0-9a-f]{8})\z")]
    private static partial Regex BuiltInForm();

    [GeneratedRegex(@"^v?([1-9][0-9]*)\z")]
    private static partial Regex VersionForm();
}
