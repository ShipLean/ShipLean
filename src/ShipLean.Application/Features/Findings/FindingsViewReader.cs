using System.Data;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.Findings.View;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Findings;

namespace ShipLean.Application.Features.Findings;

public sealed class FindingsViewReader(IProjectAccess access, IFindingsGate gate, NpgsqlDataSource dataSource, TimeProvider time) : IFindingsView
{
    private const int PeriodDays = 28;
    private const int NameLimit = 200;
    private const int AgentLimit = 10;

    public async Task<FindingsViewDto> GetAsync(Guid projectId, FindingsQuery query, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);

        var now = time.GetUtcNow();
        var chosen = query.Installation;
        var span = new
        {
            projectId,
            installation = chosen,
            now,
            currentFrom = now.AddDays(-PeriodDays),
            from = now.AddDays(-2 * PeriodDays),
        };
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        // One snapshot for every read, so an event stored while the page loads is in all of its numbers or in none.
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(FindingsViewSql.ReadOnly, transaction: transaction, cancellationToken: cancellationToken));
        CommandDefinition Command(string sql, object parameters) => new(sql, parameters, transaction, cancellationToken: cancellationToken);

        // Postgres text can't hold a NUL, so no installation has one.
        var project = chosen?.Contains('\0') == true
            ? null
            : await connection.QuerySingleAsync<ProjectRow>(Command(FindingsViewSql.Project, span));
        if (project is not { KnownInstallation: true })
        {
            throw ApiException.Validation("This project has no installation with that name.", "installation");
        }
        if (!project.HasNames)
        {
            return new(project.AppName, FindingsLabels.Period, FindingsLabels.Installations(0, chosen), null, chosen, Empty: true, [], [], null, null);
        }

        var installations = (await connection.QueryAsync<InstallationRow>(Command(FindingsViewSql.Installations, span)))
            .Select(row => new FindingsViewInstallationDto(row.Name, FindingsLabels.Installation(row.Name, row.FirstAt > now.AddDays(-7))))
            .ToList();
        var activePeople = await connection.ExecuteScalarAsync<int>(Command(FindingsViewSql.ActivePeople, span));
        var names = (await connection.QueryAsync<NameRow>(Command(
            FindingsViewSql.Names, new { span.projectId, span.installation, span.now, span.currentFrom, span.from, limit = NameLimit }))).ToList();
        var agents = (await connection.QueryAsync<AgentRow>(Command(
            FindingsViewSql.Agents, new { span.projectId, span.installation, span.now, span.currentFrom, span.from, limit = AgentLimit }))).ToList();

        return new(
            project.AppName,
            FindingsLabels.Period,
            FindingsLabels.Installations(installations.Count, chosen),
            FindingsLabels.ActivePeople(activePeople),
            chosen,
            Empty: false,
            installations,
            [.. names.Select(row => ToName(row, activePeople))],
            names.Count == 0 ? null : FindingsLabels.NamesNote(names.Count, names[0].Total),
            ToAgents(agents));
    }

    private static FindingsViewNameDto ToName(NameRow row, int activePeople) => new(
        row.Name,
        row.Source,
        row.Source == "web" ? "Web" : "MCP tool",
        FindingsLabels.People(row.People, activePeople),
        FindingsLabels.PeopleLong(row.People, activePeople),
        FindingsLabels.Number(row.Uses),
        FindingsLabels.Number(row.UsesBefore),
        FindingsLabels.Change(row.Uses, row.UsesBefore));

    // Null without a tool call. The rows arrive largest first.
    private static FindingsViewAgentsDto? ToAgents(List<AgentRow> rows)
        => rows.Count == 0
            ? null
            : new(
                FindingsLabels.AgentsTotal(rows[0].Total),
                [.. rows.Select(row => new FindingsViewAgentDto(row.Name, FindingsLabels.AgentCalls(row.Calls, row.Total), FindingsLabels.BarPercent(row.Calls, rows[0].Calls)))]);

    private sealed record ProjectRow(string AppName, bool HasNames, bool KnownInstallation);

    private sealed record InstallationRow(string Name, DateTimeOffset FirstAt);

    private sealed record NameRow(string Name, string Source, int Uses, int UsesBefore, int People, int Total);

    private sealed record AgentRow(string Name, int Calls, int Total);
}
