using System.Data;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.Findings.Report;
using ShipLean.Contracts;
using ShipLean.Contracts.Findings;
using ShipLean.Contracts.Findings.Report;

namespace ShipLean.Application.Features.Findings;

public sealed class FindingsReportReader(IProjectAccess access, IFindingsGate gate, NpgsqlDataSource dataSource, TimeProvider clock) : IFindingsReport
{
    private sealed record Totals(int? People, int Uses, int UsesBefore);

    // Project and OpenUrl are left empty: the tool fills them.
    public async Task<FindingsReportDto> GetAsync(Guid projectId, FindingsReportQuery query, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        var asked = FindingsReportArguments.Checked(query);

        var now = clock.GetUtcNow();
        var period = TimeSpan.FromDays(asked.Days);
        var names = asked.Names?.ToArray();
        var parameters = new { projectId, now, from = now - period, before = now - period - period, installation = asked.Installation, names, byTag = asked.ByTag };
        CommandDefinition Command(string sql) => new(sql, parameters, cancellationToken: cancellationToken);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        // One snapshot for the whole report: events that arrive while it is read would otherwise be in some numbers and not in others.
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        await connection.ExecuteAsync(Command("SET TRANSACTION READ ONLY"));
        if (asked.Installation is not null && !await connection.ExecuteScalarAsync<bool>(Command(FindingsReportSql.InstallationExists)))
        {
            throw FindingsReportArguments.UnknownInstallation();
        }

        var app = await connection.QuerySingleAsync<string>(Command(FindingsReportSql.AppName));
        var activePeople = await connection.ExecuteScalarAsync<int?>(Command(FindingsReportSql.ActivePeople));
        var rows = (await connection.QueryAsync<FindingsReportNameDto>(
            Command(names is null ? FindingsReportSql.MostUsedNames : FindingsReportSql.ListedNames))).ToArray();
        var together = names is null
            ? null
            : TogetherOf(await connection.QuerySingleAsync<Totals>(Command(FindingsReportSql.Together)), activePeople);
        var byTag = asked.ByTag is null ? null : (await connection.QueryAsync<FindingsTagValueDto>(Command(FindingsReportSql.ByTag))).ToArray();

        return new FindingsReportDto("", app, asked.Days, asked.Installation, activePeople, rows, together, byTag, "");
    }

    private static FindingsTogetherDto TogetherOf(Totals totals, int? activePeople)
        => new(
            totals.People,
            Percent(totals.People, activePeople),
            totals.Uses,
            totals.UsesBefore,
            Percent(totals.Uses - totals.UsesBefore, totals.UsesBefore));

    private static int? Percent(int? part, int? whole)
        => part is { } some && whole is > 0
            ? (int)Math.Round(some * 100m / whole.Value, MidpointRounding.AwayFromZero)
            : null;
}
