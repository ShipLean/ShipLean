using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.Instance.AgentConnections;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Mcp.Settings;

// project_settings: what a member reads, and that no secret is in it.
[TestFixture]
public class ProjectSettingsToolTests : SettingsToolFixture
{
    private static readonly string[] SectionNames = ["general", "sprints", "states", "members", "issue_intake", "demos", "youtube", "inspection"];

    [Test]
    public async Task ProjectSettings_WhenMember_ShouldReturnEverySection()
    {
        var project = await ProjectAsync();

        var settings = await OkAsync("project_settings", project, "{}", TestUser.Priya);

        settings.GetProperty("can_edit").GetBoolean().ShouldBeFalse();
        settings.GetProperty("open_url").GetString().ShouldNotBeNull().ShouldEndWith($"/p/{project.Key}/settings/general");
        settings.GetProperty("general").GetProperty("name").GetString().ShouldBe($"Project {project.Key}");
        settings.GetProperty("sprints").GetProperty("sprint_naming").GetString().ShouldBe("number");
        settings.GetProperty("members").EnumerateArray().Select(m => m.GetProperty("role").GetString()).ShouldBe(["admin", "member"], ignoreOrder: true);
        settings.GetProperty("issue_intake").GetProperty("webhook_secret_set").GetBoolean().ShouldBeFalse();
        settings.GetProperty("demos").GetProperty("logo_set").GetBoolean().ShouldBeFalse();
        settings.GetProperty("youtube").GetProperty("status").GetString().ShouldBe("off");
        settings.GetProperty("inspection").ValueKind.ShouldBe(JsonValueKind.Null);
        var stories = settings.GetProperty("states").EnumerateArray().Where(s => s.GetProperty("type").GetString() == "story").ToList();
        stories.Select(s => s.GetProperty("name").GetString()).ShouldBe(["New", "Active", "Resolved", "Closed", "Removed"]);
        stories.Select(s => s.GetProperty("category").GetString()).ShouldBe(["proposed", "in_progress", "resolved", "completed", "removed"]);
    }

    [Test]
    public async Task ProjectSettings_WhenAdmin_ShouldSayTheyCanEdit()
    {
        (await OkAsync("project_settings", await ProjectAsync(), "{}")).GetProperty("can_edit").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task ProjectSettings_WhenSectionGiven_ShouldReturnOnlyThatOne([ValueSource(nameof(SectionNames))] string section)
    {
        var settings = await OkAsync("project_settings", await ProjectAsync(), $$"""{"section":"{{section}}"}""");

        settings.EnumerateObject().Where(p => SectionNames.Contains(p.Name) && p.Value.ValueKind != JsonValueKind.Null).Select(p => p.Name)
            .ShouldBe(section == "inspection" ? [] : [section]);
    }

    [Test]
    public async Task ProjectSettings_WhenSectionUnknown_ShouldNameTheSections()
    {
        var error = Error(await CallAsync("project_settings", await ProjectAsync(), """{"section":"webhooks"}"""));

        error.Field.ShouldBe("section");
        SectionNames.ShouldAllBe(name => error.Message.Contains(name));
    }

    // Mutation: return the agent connection option's id or receiver address, or any stored secret.
    [Test]
    public async Task ProjectSettings_WhenAgentConnectionHasSecrets_ShouldReturnOnlyItsName()
    {
        var project = await ProjectAsync();
        const string secret = "the-signing-secret";
        var stored = Host.Services.GetRequiredService<AgentConnectionSecrets>().Protect(secret);
        string name;
        await using (var database = await OpenDatabaseAsync())
        {
            var id = await AgentSessionSeeds.InsertConnectionAsync(database);
            name = $"Seeded relay {id:N}";
            await database.ExecuteAsync("UPDATE agent_connection SET signing_secret_protected = @stored WHERE id = @id", new { id, stored });
            await database.ExecuteAsync("UPDATE project SET agent_connection_id = @id WHERE id = @project", new { id, project = project.Id });
        }

        var reply = await CallAsync("project_settings", project, "{}", TestUser.Priya);

        var general = reply.Structured().GetProperty("general");
        general.GetProperty("agent_connection").GetString().ShouldBe(name);
        general.GetProperty("agent_connections").EnumerateArray().Select(c => c.GetString()).ShouldContain(name);
        reply.Body.ShouldNotContain(secret);
        reply.Body.ShouldNotContain(stored);
        reply.Body.ShouldNotContain("relay.example.com");
    }
}
