using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.ProjectSettings;

// The name a project's app sends with its findings: 1 to 60 characters, none of them a control character.
internal static class FindingsAppName
{
    private const int Longest = 60;

    public static string? AsSaved(string? wanted, string? saved, bool enabled, string projectName)
    {
        var name = wanted?.Trim();
        if (!string.IsNullOrEmpty(name))
        {
            return name.Length <= Longest && !name.Any(char.IsControl)
                ? name
                : throw Refused($"An app name is at most {Longest} characters, with no control characters.");
        }

        return saved is null && enabled ? FromProjectName(projectName) : saved;
    }

    public static ApiException Refused(string message) => ApiException.Validation(message, "findingsAppName");

    // A project's name may be longer than an app's: it is cut, never in the middle of a surrogate pair.
    private static string FromProjectName(string projectName)
    {
        var name = string.Concat(projectName.Where(c => !char.IsControl(c))).Trim();
        if (name.Length > Longest)
        {
            name = name[..(char.IsHighSurrogate(name[Longest - 1]) ? Longest - 1 : Longest)].TrimEnd();
        }

        return name.Length > 0 ? name : throw Refused("Give the app a name.");
    }
}
