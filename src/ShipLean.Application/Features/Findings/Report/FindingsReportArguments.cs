using ShipLean.Application.Features.Findings.Intake;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Findings.Report;

namespace ShipLean.Application.Features.Findings.Report;

// The rules of findings_report's arguments. A refusal names the argument.
internal static class FindingsReportArguments
{
    // The query with repeated names folded, and the installation in the one form it is stored in.
    public static FindingsReportQuery Checked(FindingsReportQuery query)
    {
        if (query.Days is < 1 or > 180)
        {
            throw ApiException.Validation("days is 1 to 180.", "days");
        }

        // The limit counts the list as sent, before repeats are folded. A NUL can't be in a stored name, and Postgres refuses one.
        if (query.Names is { } names && (names.Count is < 1 or > 20 || names.Any(name => string.IsNullOrWhiteSpace(name) || name.Contains('\0'))))
        {
            throw ApiException.Validation("names is 1 to 20 event or tool names.", "names");
        }

        if (query.ByTag is { } tag && (string.IsNullOrWhiteSpace(tag) || tag.Length > 40 || tag.Contains('\0')))
        {
            throw ApiException.Validation("by_tag is a tag's name of 1 to 40 characters.", "by_tag");
        }

        // What isn't a host can't have sent anything.
        var installation = query.Installation is null ? null : FindingsInstallation.FromHost(query.Installation) ?? throw UnknownInstallation();

        return query.ByTag is not null && query.Names is null
            ? throw ApiException.Validation("by_tag splits the listed names: give names too.", "by_tag")
            : query with { Names = query.Names?.Distinct(StringComparer.Ordinal).ToArray(), Installation = installation };
    }

    public static ApiException UnknownInstallation()
        => ApiException.Validation("No events have arrived from that installation. Give the host the app runs on, such as notes.example.com.", "installation");
}
