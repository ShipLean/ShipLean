using System.Text;
using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.TestSupport.Builders;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Findings.Report;

// A project of one test's own, with Findings on, and the events that arrived for it before "now", written straight into the tables.
internal sealed class ReportedProject(NpgsqlConnection connection, ArrangedProject project, DateTimeOffset now)
{
    public const string Installation = "prod.example.com";

    public Guid Id => project.Id;

    public string Key => project.Key;

    public string AppName => $"App {project.Key}";

    // The same project written through another connection, such as one that holds a lock.
    public ReportedProject On(NpgsqlConnection other) => new(other, project, now);

    public static async Task<ReportedProject> CreateAsync(NpgsqlConnection connection, DateTimeOffset now, params (Guid UserId, ProjectRole Role)[] members)
    {
        var project = new ReportedProject(connection, await ArrangedProject.CreateAsync(connection, members), now);
        await ProjectFindings.SetEnabledAsync(connection, project.Id, project.AppName);
        return project;
    }

    // One event, daysAgo days before now, with what the collector writes beside it: the name and the installation.
    public async Task SentAsync(
        string name, string source = "web", double daysAgo = 1, string? person = null, string installation = Installation, double? number = null, string tags = "{}")
    {
        var at = now - TimeSpan.FromDays(daysAgo);
        await connection.ExecuteAsync(
            """
            INSERT INTO finding (project_id, at, received_at, source, installation, name, number, person, tags, library)
            VALUES (@Id, @at, @at, @source, @installation, @name, @number, @hash, @tags::jsonb, 'js/0.1.0');
            INSERT INTO finding_name (project_id, source, name, first_at) VALUES (@Id, @source, @name, @at) ON CONFLICT DO NOTHING;
            INSERT INTO finding_installation (project_id, installation, first_at) VALUES (@Id, @installation, @at) ON CONFLICT DO NOTHING;
            """,
            new { Id, at, source, installation, name, number, hash = person is null ? null : Encoding.UTF8.GetBytes(person), tags });
    }
}
