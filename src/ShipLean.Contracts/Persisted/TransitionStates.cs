using ShipLean.Contracts.Refs;

namespace ShipLean.Contracts.Persisted;

// The one place that keeps stored transitions in step with a project's states. Pure: no I/O, no clock.
public static class TransitionStates
{
    private const string AgentKind = "agent";

    // Every From state: Froms, or [From] for a document without it. Empty means any state.
    public static IReadOnlyList<StateRefJson> FromsOf(TransitionJson transition)
        => transition.Froms ?? (transition.From is null ? [] : [transition.From]);

    // Pass every state of the project, archived ones included. A live id refreshes its stored name. An archived (or unknown) id
    // re-binds to the live state of the transition's own type whose name matches (case-insensitive), with that state's id and
    // name. Anything else is left as it is. Each From is refreshed and re-bound on its own, and From stays the first of Froms. A
    // re-bind that would make two transitions share a type, From and To, or send one from a state to itself, is skipped, as is one
    // that leaves the transition Invalid. The order is kept, an unchanged transition stays equal, and normalising twice changes
    // nothing more.
    public static IReadOnlyList<TransitionJson> Normalize(IReadOnlyList<TransitionJson> transitions, IReadOnlyCollection<TransitionState> statesInclArchived)
    {
        var live = statesInclArchived.Where(s => !s.Archived).ToList();
        var refreshed = transitions
            .Select(t => With(t, [.. FromsOf(t).Select(f => Refresh(t.Type, f, live))], Refresh(t.Type, t.To, live)))
            .ToList();
        var taken = refreshed.Where(t => IsValid(t, live)).SelectMany(Keys).ToHashSet();
        var result = new List<TransitionJson>();
        foreach (var transition in refreshed)
        {
            if (Rebound(transition, live, taken) is { } bound)
            {
                taken.UnionWith(Keys(bound));
                result.Add(bound);
            }
            else
            {
                result.Add(transition);
            }
        }
        return result;
    }

    // The transition one move fires: a valid one with an agent action, a named From before any state. Pass every state of the
    // project, archived ones included.
    public static TransitionJson? Match(IReadOnlyList<TransitionJson> transitions, IReadOnlyCollection<TransitionState> states, WorkItemTypeId type, Guid fromStateId, Guid toStateId)
    {
        var live = states.Where(s => !s.Archived).ToList();
        // Only a transition with an agent action competes: a named From without one must not silence any state.
        var candidates = Normalize(transitions, states)
            .Where(t => t.Type == type && t.To.StateId == toStateId && IsValid(t, live) && t.Actions.Any(a => a.Kind == AgentKind))
            .ToList();
        return candidates.Find(t => FromsOf(t).Any(f => f.StateId == fromStateId && Has(type, f, live)))
            ?? candidates.Find(t => FromsOf(t).Count == 0);
    }

    // The board level whose settings hold a type's transitions; null for types that have no Automations (Epic, Task).
    public static string? BoardLevel(WorkItemTypeId type) => type switch
    {
        WorkItemTypeId.Story or WorkItemTypeId.Bug or WorkItemTypeId.Action => "stories",
        WorkItemTypeId.Feature => "features",
        _ => null,
    };

    // Valid: the to state is live, and it starts from any state or at least one From state is live. All of the transition's type.
    public static bool IsValid(TransitionJson transition, IReadOnlyCollection<TransitionState> liveStates)
    {
        var froms = FromsOf(transition);
        return Has(transition.Type, transition.To, liveStates) && (froms.Count == 0 || froms.Any(f => Has(transition.Type, f, liveStates)));
    }

    private static bool Has(WorkItemTypeId type, StateRefJson state, IReadOnlyCollection<TransitionState> live)
        => live.Any(s => !s.Archived && s.Type == type && s.Id == state.StateId);

    // The transition with these From states and this To; the same instance when nothing differs. An older document keeps no Froms.
    private static TransitionJson With(TransitionJson transition, List<StateRefJson> froms, StateRefJson to)
    {
        if (to == transition.To && froms.SequenceEqual(FromsOf(transition)))
        {
            return transition;
        }
        return transition with { From = froms.Count == 0 ? null : froms[0], To = to, Froms = transition.Froms is null ? null : froms };
    }

    // Null when nothing is re-bound: there was nothing to do, or doing it is not allowed.
    private static TransitionJson? Rebound(TransitionJson transition, List<TransitionState> live, HashSet<(WorkItemTypeId, Guid?, Guid)> taken)
    {
        var type = transition.Type;
        var to = Rebind(type, transition.To, live);
        var toMoved = to != transition.To;
        if (toMoved && FromsOf(transition).Count == 0 && taken.Contains((type, null, to.StateId)))
        {
            return null;
        }
        var froms = new List<StateRefJson>();
        foreach (var from in FromsOf(transition))
        {
            var bound = Rebind(type, from, live);
            if (bound != from && (bound.StateId == to.StateId || taken.Contains((type, bound.StateId, to.StateId)) || froms.Concat(FromsOf(transition)).Any(f => f.StateId == bound.StateId)))
            {
                bound = from;
            }
            // A live From that the new To would collide with cannot be dropped, so the To stays. A removed From collides with nothing:
            // counting one would let a later pass, after it was re-bound elsewhere, change what this one left.
            if (toMoved && Has(type, bound, live) && (bound.StateId == to.StateId || taken.Contains((type, bound.StateId, to.StateId))))
            {
                return null;
            }
            froms.Add(bound);
        }
        var result = With(transition, froms, to);
        return ReferenceEquals(result, transition) || !IsValid(result, live) ? null : result;
    }

    private static StateRefJson Refresh(WorkItemTypeId type, StateRefJson state, List<TransitionState> live)
        => live.Find(s => s.Type == type && s.Id == state.StateId) is { } found ? state with { Name = found.Name } : state;

    private static StateRefJson Rebind(WorkItemTypeId type, StateRefJson state, List<TransitionState> live)
    {
        if (live.Exists(s => s.Type == type && s.Id == state.StateId))
        {
            return state;
        }
        var match = live.Find(s => s.Type == type && string.Equals(s.Name, state.Name, StringComparison.OrdinalIgnoreCase));
        return match is null ? state : new StateRefJson(match.Id, match.Name);
    }

    // What no two transitions may share: one key for each From state, or one for any state.
    private static IEnumerable<(WorkItemTypeId, Guid?, Guid)> Keys(TransitionJson transition)
    {
        var froms = FromsOf(transition);
        return froms.Count == 0
            ? [(transition.Type, null, transition.To.StateId)]
            : froms.Select(f => (transition.Type, (Guid?)f.StateId, transition.To.StateId));
    }
}
