using System.Text.Json;
using System.Text.Json.Nodes;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;

namespace ShipLean.Application.Features.Boards.Settings;

// The merge of a board settings put, section by section. A section is a top-level property of BoardSettingsJson.
internal static class BoardSections
{
    public static (BoardSettingsJson Merged, List<string> MergedSections) Merge(BoardSettingsJson current, BoardSettingsJson basedOn, BoardSettingsJson mine)
    {
        BoardSettingsValidation.CheckWellFormed(basedOn, "basedOn");
        BoardSettingsValidation.CheckWellFormed(mine, "settings");
        // A missing transitions section (a client from before it existed) is no change: the stored one is kept.
        basedOn = basedOn with { Transitions = basedOn.Transitions ?? [] };
        mine = mine with { Transitions = mine.Transitions ?? basedOn.Transitions };
        // Both sides, so a client that does not know Froms is not seen to differ from the stored transitions by lacking them.
        var sentBasedOn = basedOn.Transitions;
        basedOn = basedOn with { Transitions = KeepStoredFroms(sentBasedOn, sentBasedOn, current.Transitions) };
        mine = mine with { Transitions = KeepStoredFroms(mine.Transitions, sentBasedOn, current.Transitions) };
        var currentNode = ToNode(current);
        var baseNode = ToNode(basedOn);
        var mineNode = ToNode(mine);
        var merged = new JsonObject();
        var mergedSections = new List<string>();
        foreach (var (name, currentValue) in currentNode)
        {
            var mineChanged = !JsonNode.DeepEquals(mineNode[name], baseNode[name]);
            var otherChanged = !JsonNode.DeepEquals(currentValue, baseNode[name]);
            merged[name] = (mineChanged ? mineNode[name] : currentValue)?.DeepClone();
            if (!mineChanged && otherChanged)
            {
                mergedSections.Add(name);
            }
        }
        try
        {
            var document = merged.Deserialize<BoardSettingsJson>(PersistedJson.Options)
                ?? throw ApiException.Validation("The board settings are not a document.");
            return (document, mergedSections);
        }
        catch (JsonException)
        {
            throw ApiException.Validation("The board settings are not a document.");
        }
    }

    // How a transition is stored: its From states once each, in the order of the type's states (a removed one after the live
    // ones), and From the first of them. A list with the same states in the same order as the stored one is not sorted again,
    // so a save of something else does not change it. A transition without Froms is left as it is.
    public static IReadOnlyList<TransitionJson> WriteForm(
        IReadOnlyList<TransitionJson> transitions, IReadOnlyList<TransitionJson> stored, IReadOnlyDictionary<WorkItemTypeId, List<StateRef>> statesByType)
        => [.. transitions.Select(t => t.Froms is null ? t : Written(t, stored.FirstOrDefault(s => s.Id == t.Id), statesByType.GetValueOrDefault(t.Type) ?? []))];

    private static TransitionJson Written(TransitionJson transition, TransitionJson? before, List<StateRef> states)
    {
        var asStored = before is not null && TransitionStates.FromsOf(before).Select(f => f.StateId).SequenceEqual(transition.Froms!.Select(f => f.StateId));
        var froms = asStored
            ? transition.Froms!
            : [.. transition.Froms!
                .DistinctBy(f => f.StateId)
                .OrderBy(f => states.FindIndex(s => s.Id == f.StateId) is var at && at < 0 ? states.Count : at)];
        return transition with { From = froms.Count == 0 ? null : froms[0], Froms = froms };
    }

    // A transition sent without Froms keeps the stored list of its id when its From is the stored first one, or the one the
    // client started from (it did not change it, though someone else may have).
    private static List<TransitionJson> KeepStoredFroms(
        IReadOnlyList<TransitionJson> sent, IReadOnlyList<TransitionJson> basedOn, IReadOnlyList<TransitionJson> stored)
        => [.. sent.Select(t => t.Froms is null
            && stored.FirstOrDefault(s => s.Id == t.Id) is { Froms: not null } before
            && (FirstFrom(before) == t.From?.StateId || basedOn.Any(b => b.Id == t.Id && b.From?.StateId == t.From?.StateId))
                ? t with { Froms = before.Froms }
                : t)];

    private static Guid? FirstFrom(TransitionJson transition)
        => TransitionStates.FromsOf(transition).Select(f => (Guid?)f.StateId).FirstOrDefault();

    private static JsonObject ToNode(BoardSettingsJson settings)
        => JsonSerializer.SerializeToNode(settings, PersistedJson.Options)!.AsObject();
}
