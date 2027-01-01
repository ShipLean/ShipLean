using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Findings;

namespace ShipLean.Application.Features.Findings.Intake;

// The rules of K1. A broken one is a validation error whose message and field never repeat what was sent.
internal static partial class FindingsRules
{
    private const int LongestApp = 60;
    private const int LongestLibrary = 40;
    private const int LongestPerson = 200;
    private const int MostEvents = 100;
    private const int MostTags = 10;
    private const int LongestTagKey = 40;
    private const int LongestTagValue = 100;
    private const long LatestTime = 253402300799999;

    public static FindingsBatch Check(FindingsBatchDto batch, FindingsSender sender)
    {
        var app = Text(batch.App?.Trim(), LongestApp, "app");
        var library = Text(batch.Library, LongestLibrary, "library");
        var source = SourceOf(library);
        var sent = Time(batch.Sent, "sent");
        if (batch.Events is not { Count: >= 1 and <= MostEvents } events)
        {
            throw Refused("A batch has 1 to 100 events.", "events");
        }

        var web = source == "web";
        var origin = web ? FindingsInstallation.FromOrigin(sender.Origin) ?? throw Refused("A web batch needs an Origin with a host.", "origin") : null;
        var batchPerson = web ? Person(batch.Person) : null;
        return new FindingsBatch(app, library, source, sent, [.. events.Select(e => Event(e, origin, batchPerson))]);
    }

    // origin is the installation of a web batch and null for an mcp one, whose events carry their own.
    private static FindingsBatchEvent Event(FindingsEventDto? e, string? origin, string? batchPerson)
    {
        if (e is null)
        {
            throw Refused("An event can't be null.", "events");
        }

        if (e.Name is null || !EventName().IsMatch(e.Name))
        {
            throw Refused("An event's name is 1 to 100 letters, digits and . _ : / - and starts with a letter or digit.", "name");
        }

        var at = Time(e.At, "at");
        if (e.Number is { } number && !double.IsFinite(number))
        {
            throw Refused("An event's number is a finite number.", "number");
        }

        var tags = Tags(e.Tags);
        return origin is null
            ? new FindingsBatchEvent(
                e.Name, e.Number, tags, at,
                FindingsInstallation.FromHost(e.Installation) ?? throw Refused("An event needs an installation: a host, with its port.", "installation"),
                Person(e.Person), Outcome(e.Outcome), Duration(e.DurationMs), Agent(e.Agent))
            : new FindingsBatchEvent(e.Name, e.Number, tags, at, origin, batchPerson, null, null, null);
    }

    private static string Text(string? text, int longest, string field)
        => text is { Length: > 0 } && text.Length <= longest && FindingsText.IsStorable(text)
            ? text
            : throw Refused(string.Create(CultureInfo.InvariantCulture, $"This is text of 1 to {longest} characters."), field);

    private static string SourceOf(string library)
    {
        if (library.StartsWith("js/", StringComparison.Ordinal))
        {
            return "web";
        }

        return library.StartsWith("mcp-", StringComparison.Ordinal) ? "mcp" : throw Refused("The library is not one of ours.", "library");
    }

    private static long Time(long? time, string field)
        => time is >= 0 and <= LatestTime ? time.Value : throw Refused("A time is a whole number of Unix milliseconds.", field);

    // No id and an empty one both mean no person: an empty id would count everyone without one as the same person.
    private static string? Person(string? person)
        => string.IsNullOrEmpty(person) ? null : Text(person, LongestPerson, "person");

    private static string? Outcome(string? outcome)
        => outcome is null or "ok" or "error" ? outcome : throw Refused("An outcome is ok or error.", "outcome");

    private static int? Duration(int? duration)
        => duration is null or >= 0 ? duration : throw Refused("A duration is not below 0.", "durationMs");

    private static string Agent(FindingsEventAgentDto? agent)
    {
        string?[] texts = [agent?.ClientInfo, agent?.Originator, agent?.UserAgent];
        return texts.All(text => text is null || FindingsText.IsStorable(text))
            ? FindingsAgentName.From(agent)
            : throw Refused("An agent's text can't be stored.", "agent");
    }

    private static string Tags(IReadOnlyDictionary<string, JsonElement>? tags)
    {
        if (tags is null)
        {
            return "{}";
        }

        if (tags.Count > MostTags)
        {
            throw Refused("An event has at most 10 tags.", "tags");
        }

        return JsonSerializer.Serialize(tags.ToDictionary(tag => Text(tag.Key, LongestTagKey, "tags"), tag => TagValue(tag.Value)));
    }

    // Text, a number or a boolean, each stored as text. A number keeps the digits it was sent with.
    private static string TagValue(JsonElement value)
    {
        var text = value.ValueKind switch
        {
            JsonValueKind.String => StringOf(value),
            JsonValueKind.Number when value.TryGetDouble(out var number) && double.IsFinite(number) => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };
        return text is not null && text.Length <= LongestTagValue && FindingsText.IsStorable(text)
            ? text
            : throw Refused("A tag's value is text of at most 100 characters, a number or a boolean.", "tags");
    }

    // A JsonElement holds its text unread: a lone surrogate or a broken byte shows only here.
    private static string? StringOf(JsonElement value)
    {
        try
        {
            return value.GetString();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static ApiException Refused(string message, string field) => ApiException.Validation(message, field);

    // \z, not $: $ would let a trailing line break through.
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._:/-]{0,99}\z", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex EventName();
}
