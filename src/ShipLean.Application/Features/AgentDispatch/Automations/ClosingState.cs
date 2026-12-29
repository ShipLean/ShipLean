using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

// The closing block of an agent's final message. Name is the state it named (untrusted text); Body is the message without the block.
public sealed record ClosingState(ClosingStateKind Kind, string? Name, string Body)
{
    private const string BlockName = "shiplean-state";
    private const int NameLength = 100;
    private const int FenceLength = 3;
    private const int MaxFenceIndent = 3;

    private static readonly JsonSerializerOptions Names = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // Only a closed shiplean-state block that is the last thing in the message counts. Fences are followed from the top, so a block
    // quoted inside another fence is that fence's text. One pass over the lines.
    public static ClosingState Parse(string? body)
    {
        var text = body ?? "";
        Fence? open = null;
        var lines = new List<string>();
        (int Start, List<string> Lines)? last = null;
        var start = 0;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var fence = FenceAt(line, start);
            if (open is null)
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    last = null;
                }
                // A backtick fence's info string cannot hold a backtick: such a line is plain text.
                open = fence is { Mark: '`' } && fence.Info.Contains('`') ? null : fence;
                lines = [];
            }
            else if (fence is not null && fence.Mark == open.Mark && fence.Length >= open.Length && fence.Info.Length == 0)
            {
                last = open is { Mark: '`', Info: BlockName } ? (open.Start, lines) : null;
                open = null;
            }
            else
            {
                lines.Add(line);
            }
            start += raw.Length + 1;
        }

        // An open fence clears last when it opens, so a block that is still here has nothing after it but blank lines.
        if (last is not { } block)
        {
            return new ClosingState(ClosingStateKind.None, null, text.TrimEnd());
        }
        var rest = text[..block.Start].TrimEnd();
        var named = block.Lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        var name = named.Count == 1 ? Clean(named[0]) : "";
        return name.Length == 0
            ? new ClosingState(ClosingStateKind.Unreadable, null, rest)
            : new ClosingState(ClosingStateKind.Named, name, rest);
    }

    // The states an agent may name: the live ones of the type outside the Removed category, in the order given.
    public static IReadOnlyList<TransitionState> Allowed(IReadOnlyCollection<TransitionState> states, WorkItemTypeId type)
        => [.. states.Where(s => !s.Archived && s.Type == type && s.Category != StateCategory.Removed)];

    // The allowed state with this name, ignoring case. Both sides are cleaned and cut as a parsed name is, so a state whose name
    // holds a joiner or is longer than the cut is still found. Null when none or more than one fits.
    public static TransitionState? Match(string name, IReadOnlyCollection<TransitionState> states, WorkItemTypeId type)
    {
        var wanted = Clean(name);
        var found = Allowed(states, type).Where(s => string.Equals(Clean(s.Name), wanted, StringComparison.OrdinalIgnoreCase)).Take(2).ToList();
        return found.Count == 1 ? found[0] : null;
    }

    // What the agent is told after the automation's prompt. The names go in as JSON, so none can break out of the list.
    public static string Guidance(string typeName, IReadOnlyList<string> stateNames) =>
        $"""
        When you are done, you can move this {typeName} to another state. To do that, end your final message with a fenced block named {BlockName} that holds one state name, like this:

        ```{BlockName}
        <state name>
        ```

        Nothing may come after the block. The names you may use are: {JsonSerializer.Serialize(stateNames, Names)}
        Leave the block out to keep the current state. While you run, ShipLean refuses your changes to this item's state over MCP.
        """;

    private static Fence? FenceAt(string line, int start)
    {
        var indent = line.Length - line.TrimStart(' ').Length;
        if (indent > MaxFenceIndent || indent == line.Length || line[indent] is not ('`' or '~'))
        {
            return null;
        }
        var mark = line[indent];
        var length = line.Length - indent - line[indent..].TrimStart(mark).Length;
        return length < FenceLength ? null : new Fence(mark, length, line[(indent + length)..].Trim(), start);
    }

    // Without what cannot be seen or reorders text (controls, bidi marks, zero widths, line separators), trimmed and cut.
    private static string Clean(string line)
    {
        var name = string.Concat(line.EnumerateRunes().Where(IsShown)).Trim();
        if (name.Length <= NameLength)
        {
            return name;
        }
        var cut = char.IsHighSurrogate(name[NameLength - 1]) ? NameLength - 1 : NameLength;
        return name[..cut].TrimEnd();
    }

    private static bool IsShown(Rune rune)
        => Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator);

    private sealed record Fence(char Mark, int Length, string Info, int Start);
}
