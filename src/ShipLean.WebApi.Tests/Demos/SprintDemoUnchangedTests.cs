using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Contracts.Demos;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.AgentDispatch;

namespace ShipLean.WebApi.Tests.Demos;

// The sprint demo shares its reply parts with the Feature demo. Its words stay its own: no "just now", and straight quotes round the agent's words.
// SprintDemoReaderTests, SprintDemoViewerZoneTests and SprintDemoEndReasonTests cover the other states and fields.
[TestFixture]
public class SprintDemoUnchangedTests : ApiFixture
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    [TestCase("requested", SprintDemoStatus.Requested, null)]
    [TestCase("working", SprintDemoStatus.Working, null)]
    [TestCase("failed", SprintDemoStatus.Failed, "The agent session ended without uploading a video. It said: \"No port.\"")]
    public async Task SprintDemo_WhenAskedFor_ShouldKeepItsOwnWords(string state, SprintDemoStatus status, string? message)
    {
        await using var database = await OpenDatabaseAsync();
        var project = await AgentDispatchArrange.CreateAsync(database, Api.ActingAs(TestUser.Joel), connection: true, repository: true);
        var sprintId = await DemoRunArrange.NewSprintAsync(database, project.Project.Id);
        await database.ExecuteAsync("UPDATE sprint SET rollover_status = 'decided' WHERE id = @sprintId", new { sprintId });
        using var scope = Host.Services.CreateScope();
        var itemId = await scope.ServiceProvider.GetRequiredService<IDemoRunStarter>().GetOrCreateItemAsync(project.Project.Id, sprintId, "Sprint 23", CancellationToken.None);
        var now = TimeProvider.System.GetUtcNow();
        await database.ExecuteAsync(
            "UPDATE sprint SET demo_requested_at = @now, demo_requested_by = @by, demo_requested_via = 'button' WHERE id = @sprintId",
            new { sprintId, now, by = SeedIds.Users.Joel });
        if (state != "requested")
        {
            var connectionId = await AgentSessionSeeds.InsertConnectionAsync(database);
            var sessionId = await new AgentSessionSeeds(itemId, connectionId).WithState(state == "working" ? "working" : "completed").WithCreatedAt(now.AddSeconds(1))
                .InsertAsync(database);
            await database.ExecuteAsync(
                "INSERT INTO agent_activity (id, session_id, type, body, created_at) VALUES (@id, @sessionId, 'response', 'No port.', @now)",
                new { id = Guid.CreateVersion7(), sessionId, now });
        }

        using var response = await Api.ActingAs(TestUser.Joel).GetAsync($"api/sprints/{sprintId}/demo");
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        var demo = JsonSerializer.Deserialize<SprintDemoDto>(text, Wire)!;

        (demo.Status, demo.StatusMessage).ShouldBe((status, message));
        demo.Run.ShouldNotBeNull().RequestedLabel.ShouldMatch(@"^Requested (today|yesterday) at \d");
    }
}
