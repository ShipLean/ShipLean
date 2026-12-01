using Dapper;
using Npgsql;
using ShipLean.Contracts.Meetings;

namespace ShipLean.Application.Features.Meetings;

// A name becomes a member only when exactly one active project member has it as their display name, first name or email,
// compared trimmed and case-insensitive (no prefixes or initials: a loose match would link the wrong person). No match or
// several matches leave it as text; Candidates says how many members matched.
public sealed class AttendeeMatcher(NpgsqlDataSource dataSource) : IAttendeeMatcher
{
    private const string MembersSql = """
        SELECT u.id, u.name, u.email
        FROM project_member pm JOIN app_user u ON u.id = pm.user_id
        WHERE pm.project_id = @projectId AND pm.archived_at IS NULL AND u.disabled_at IS NULL
        """;

    public async Task<IReadOnlyList<AttendeeMatchDto>> MatchAsync(Guid projectId, IReadOnlyList<string> names, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var members = (await connection.QueryAsync<Member>(new CommandDefinition(MembersSql, new { projectId }, cancellationToken: cancellationToken))).ToList();
        return [.. names.Select(name => Resolve(name, members))];
    }

    private static AttendeeMatchDto Resolve(string name, List<Member> members)
    {
        var wanted = name.Trim();
        var found = members.Where(m => Same(m.Name, wanted) || Same(FirstName(m.Name), wanted) || Same(m.Email, wanted)).ToList();
        return found.Count == 1
            ? new AttendeeMatchDto(name, true, found[0].Id, found[0].Name, 1)
            : new AttendeeMatchDto(name, false, null, null, found.Count);
    }

    private static string FirstName(string name) => name.Trim().Split(' ', 2)[0];

    private static bool Same(string a, string b) => string.Equals(a.Trim(), b, StringComparison.OrdinalIgnoreCase);

    private sealed record Member(Guid Id, string Name, string Email);
}
