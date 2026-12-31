using System.Text;
using ShipLean.Application.Features.Prompts.Sections;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;

namespace ShipLean.Application.Features.Prompts.Writes;

// The rules a save checks, shared by DbPromptWrites and DbPromptSavePreview so both throw the same errors in the same order (C2, C3):
// Note (only its length: a blank note is allowed, D20), Text, Expected, then Changed.
internal static class PromptTextRules
{
    private const int MaxTextBytes = 65_536;
    private const int MaxNoteLength = 200;
    private const int MaxFiles = 20;
    private const int MaxFileBytes = 65_536;
    private const int MaxFileNameLength = 80;

    // The limits above as the prompts page serves them, so the editor never keeps its own copies (SHIP-2444).
    public static PromptRulesDto Rules { get; } = new(MaxNoteLength, NoteRequired: false, MaxTextBytes, MaxFiles, MaxFileBytes, MaxFileNameLength);

    // The trimmed note. It is optional (D20): a missing or blank note is stored as "".
    public static string Note(string? note)
    {
        var trimmed = note?.Trim() ?? string.Empty;
        if (trimmed.Length > MaxNoteLength)
        {
            throw ApiException.Validation($"The note is at most {MaxNoteLength} characters.", "note");
        }

        return trimmed;
    }

    // The text with \n line ends.
    public static string Text(string? text)
    {
        var normalised = Normalised(text ?? string.Empty);
        if (string.IsNullOrWhiteSpace(normalised))
        {
            throw ApiException.Validation("The prompt text can't be empty.", "text");
        }

        if (normalised.Contains('\0', StringComparison.Ordinal))
        {
            throw ApiException.Validation("The prompt text can't contain a NUL character.", "text");
        }

        if (Encoding.UTF8.GetByteCount(normalised) > MaxTextBytes)
        {
            throw ApiException.Validation("The prompt text is at most 64 KB.", "text");
        }

        if (SectionError(normalised) is { } error)
        {
            throw ApiException.Validation(error, "text");
        }

        return normalised;
    }

    // Why the agent sections can't be saved, or null. An unknown tag only warns.
    public static string? SectionError(string text)
    {
        var error = AgentSections.Check(text).FirstOrDefault(problem => problem.Kind != AgentSectionProblemKind.UnknownTag);
        if (error is null)
        {
            return null;
        }

        var what = error.Kind switch
        {
            AgentSectionProblemKind.Unclosed => $"<{error.Tag}> is never closed",
            AgentSectionProblemKind.Nested => $"<{error.Tag}> is opened inside another agent section",
            _ => $"</{error.Tag}> has no matching opening tag",
        };
        return $"Line {error.Line}: {what}.";
    }

    // The version the caller read as in use (null expected: no check) against the version in use now (null: the built-in).
    public static void Expected(PromptBase? expected, int? inUse)
    {
        if (expected is not null && expected.Version != inUse)
        {
            var now = inUse is { } number ? $"v{number}" : "the built-in";
            throw ApiException.Conflict($"The version in use changed since you read it: it is now {now}. Read the prompt again with prompts, then save.");
        }
    }

    // C4, for a save. A save that names what the page showed (fromPage) is answered in the page's words; any other in the agent's.
    public static void Expected(PromptBase? expected, int? inUse, string builtInRef, bool fromPage)
    {
        if (expected is null)
        {
            return;
        }

        if (!fromPage)
        {
            Expected(expected, inUse);
        }

        if (expected.Version != inUse)
        {
            // Saved or switched back to: "in use" is true of both.
            var now = inUse is { } number ? $"v{number}" : "The built-in";
            throw ApiException.Conflict($"{now} is now in use. Copy what you need, then reload.");
        }

        if (expected.BuiltIn is not null && expected.BuiltIn != builtInRef)
        {
            var since = fromPage ? "opened this prompt. Copy what you need, then reload." : "read it. Read the prompt again with prompts, then save.";
            throw ApiException.Conflict($"The built-in changed since you {since}");
        }
    }

    // A save with files changes nothing only when both the files (names, texts and order) and the text are those in use.
    public static void Changed(string text, IReadOnlyList<PromptFile> files, string inUse, IReadOnlyList<PromptFile> inUseFiles)
    {
        if (files.SequenceEqual(inUseFiles))
        {
            Changed(text, inUse);
        }
    }

    // The normalised new text against the text in use now (the built-in, normalised, when no version is in use).
    public static void Changed(string text, string inUse)
    {
        if (text == inUse)
        {
            throw ApiException.Validation("Nothing changed from the version in use.", "text");
        }
    }

    // The built-in text with \n line ends, as a save compares and stores it.
    public static string Normalised(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);
}
