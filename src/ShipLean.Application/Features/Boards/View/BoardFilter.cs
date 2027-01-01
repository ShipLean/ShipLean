using ShipLean.Application.WorkItems.History;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Screens;

namespace ShipLean.Application.Features.Boards.View;

// The board's filter query parameters, parsed. A card the filter hides stays on the board's counts. While sprints are off
// the sprint parameter is ignored, so an old link with one in it still shows every card.
public sealed class BoardFilter
{
    private readonly string? _text;
    private readonly IdMatch? _assignee;
    private readonly IdMatch? _owner;
    private readonly IdMatch? _sprint;
    private readonly IdMatch? _epic;
    private readonly HealthMatch? _health;
    private readonly TagMatch? _tags;

    private BoardFilter(BoardViewQuery query, bool sprintsOn)
    {
        _text = string.IsNullOrWhiteSpace(query.Q) ? null : query.Q.Trim();
        _assignee = IdMatch.Parse(query.Assignee, "assignee");
        _owner = IdMatch.Parse(query.Owner, "owner");
        _sprint = sprintsOn ? IdMatch.Parse(Single(query.Sprint), "sprint") : null;
        _epic = IdMatch.Parse(Single(query.Epic), "epic");
        _health = HealthMatch.Parse(query.Health);
        _tags = TagMatch.Parse(query.Tag, query.Untagged == true, query.Match);
    }

    public static BoardFilter From(BoardViewQuery query, bool sprintsOn) => new(query, sprintsOn);

    public bool Shows(BoardCardRow card, Guid? epicId)
        => (_text is null || card.Key.Contains(_text, StringComparison.OrdinalIgnoreCase) || card.Title.Contains(_text, StringComparison.OrdinalIgnoreCase))
        && (_assignee?.Matches(card.AssigneeId) ?? true)
        && (_owner?.Matches(card.AssigneeId) ?? true)
        && (_sprint?.Matches(card.SprintId) ?? true)
        && (_epic?.Matches(epicId) ?? true)
        && (_health?.Matches(WorkItemFieldView.ParseHealth(card.Health)) ?? true)
        && (_tags?.Matches(BoardTags.Of(card)) ?? true);

    private static string[] Single(string? value) => value is null ? [] : [value];

    // Tags match ignoring case; "none" is an ordinary tag name here. Any: a card with one of the tags (or, with untagged, no tags).
    // All: a card with every tag, and untagged is ignored. Untagged alone: a card with no tags, whatever the match is.
    private sealed record TagMatch(HashSet<string> Names, bool Untagged, bool All)
    {
        public static TagMatch? Parse(IReadOnlyList<string>? tags, bool untagged, string? match)
        {
            var all = IsAll(match);
            var names = new HashSet<string>((tags ?? []).Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()), StringComparer.OrdinalIgnoreCase);
            return names.Count == 0 && !untagged ? null : new TagMatch(names, untagged && !(all && names.Count > 0), all);
        }

        public bool Matches(IReadOnlyList<string> cardTags)
        {
            var has = cardTags.ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (Names.Count == 0)
            {
                return has.Count == 0;
            }

            var named = All ? Names.All(has.Contains) : Names.Any(has.Contains);
            return named || (Untagged && has.Count == 0);
        }

        private static bool IsAll(string? match)
        {
            if (string.IsNullOrWhiteSpace(match) || match.Trim().Equals("any", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return match.Trim().Equals("all", StringComparison.OrdinalIgnoreCase)
                ? true
                : throw ApiException.Validation("The match filter must be any or all.", "match");
        }
    }

    // One health (onTrack, atRisk, blocked, any case) matches a Feature with it; "none" matches a card with no health set.
    private sealed record HealthMatch(FeatureHealth? Health)
    {
        public static HealthMatch? Parse(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var text = value.Trim();
            if (text.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                return new HealthMatch((FeatureHealth?)null);
            }

            // Names only: Enum.TryParse would take "1" as atRisk.
            var name = Enum.GetNames<FeatureHealth>().FirstOrDefault(n => n.Equals(text, StringComparison.OrdinalIgnoreCase));
            return name is null
                ? throw ApiException.Validation("The health filter must be onTrack, atRisk, blocked or none.", "health")
                : new HealthMatch(Enum.Parse<FeatureHealth>(name));
        }

        public bool Matches(FeatureHealth? value) => value == Health;
    }

    // "none" matches a card with no value; an id matches that value; several values match a card with any of them.
    private sealed record IdMatch(HashSet<Guid?> Ids)
    {
        public static IdMatch? Parse(IReadOnlyList<string>? values, string name)
        {
            var given = (values ?? []).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()).ToList();
            return given.Count == 0 ? null : new IdMatch([.. given.Select(v => Value(v, name))]);
        }

        public bool Matches(Guid? value) => Ids.Contains(value);

        private static Guid? Value(string text, string name)
        {
            if (text.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return Guid.TryParse(text, out var id) ? id : throw ApiException.Validation($"The {name} filter must be an id or none.", name);
        }
    }
}
