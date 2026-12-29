using System.Security.Cryptography;
using System.Text;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// Cursor's run events as the Agent panel's activities. A thought is an ephemeral thought and an action is an action. A response or an error event is not
// written when it arrives: the run's end decides, because a response completes the session and an error fails it (IAgentReports), so the run's last
// response becomes the response when the run FINISHED and its last error the error when it ended in ERROR. CANCELLED maps to nothing: Stop ends its
// session itself. Every activity gets an id that follows from the run and the event, so an event read twice (a resumed or replayed stream) writes once.
// Texts reach here already scrubbed of the key and the bearer.
public static class CursorRunMap
{
    public const string StartedTooLate = "Cursor had not started the agent after 15 minutes, so ShipLean stopped it.";
    public const string FinishedWithoutText = "The Cursor agent finished the run.";
    public const string ErroredWithoutText = "The Cursor run ended with an error.";

    private static readonly string[] FenceEnds = ["\n\n", "\n```\n\n", "\n~~~\n\n"];

    // The activity for a thought or an action; null for any other event (and for one without text).
    public static AgentActivityCreate? Progress(Guid sessionId, string runId, CursorRunEvent runEvent)
    {
        var text = Limit(runEvent.Text);
        if (text is null)
        {
            return null;
        }

        return runEvent.Kind switch
        {
            "thought" => new AgentActivityCreate(sessionId, "thought", text, null, null, null, true, null, IdFor(sessionId, runId, runEvent.Kind, runEvent.Id ?? text)),
            "action" => new AgentActivityCreate(sessionId, "action", null, text, null, null, false, null, IdFor(sessionId, runId, runEvent.Kind, runEvent.Id ?? text)),
            _ => null,
        };
    }

    public static AgentActivityCreate Finished(Guid sessionId, string runId, string? response)
        => Terminal(sessionId, runId, "response", response ?? FinishedWithoutText);

    public static AgentActivityCreate Errored(Guid sessionId, string runId, string? error)
        => Terminal(sessionId, runId, "error", error ?? ErroredWithoutText);

    public static AgentActivityCreate NeverStarted(Guid sessionId, string runId)
        => Terminal(sessionId, runId, "error", StartedTooLate);

    public static string? Limit(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return text.Length <= AgentReports.MaxActivityText ? text : Cut(text);
    }

    // The start of a text that is too long. A closing block at its end names the next state, so it is kept after the cut. The cut
    // can fall inside a fence, which would swallow the block: then that fence is closed first.
    private static string Cut(string text)
    {
        var closing = ClosingState.Parse(text);
        if (closing.Kind != ClosingStateKind.None)
        {
            var block = text[closing.Body.Length..].Trim();
            var kept = FenceEnds
                .Where(end => end.Length + block.Length < AgentReports.MaxActivityText)
                .Select(end => $"{text[..(AgentReports.MaxActivityText - end.Length - block.Length)]}{end}{block}")
                .FirstOrDefault(cut => ClosingState.Parse(cut) is var again && again.Kind == closing.Kind && again.Name == closing.Name);
            if (kept is not null)
            {
                return kept;
            }
        }

        return text[..AgentReports.MaxActivityText];
    }

    private static AgentActivityCreate Terminal(Guid sessionId, string runId, string type, string text)
        => new(sessionId, type, Limit(text), null, null, null, false, null, IdFor(sessionId, runId, type, "end"));

    private static Guid IdFor(Guid sessionId, string runId, string kind, string text)
        => new(SHA256.HashData(Encoding.UTF8.GetBytes($"{sessionId:N}\n{runId}\n{kind}\n{text}")).AsSpan(0, 16));
}
