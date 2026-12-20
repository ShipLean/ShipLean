using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.AgentDispatch.Transports;

// IAgentStartLimits is asked wherever a start is planned: a limit that answers AtCapacity shows in the availability read and refuses the start.
[TestFixture]
public class AgentStartLimitsSeamTests : ApiFixture
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private readonly FullLimits _limits = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IAgentStartLimits>(_limits);

    [Test]
    public async Task Availability_WhenTheLimitAnswersAtCapacity_ShouldRefuseWithItsMessage()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var item = await arranged.CreateItemAsync(Api);
        _limits.Fill(arranged.Project.Id);

        using var response = await Api.GetAsync($"api/work-items/{item.Id}/agent-session/availability");

        var availability = JsonSerializer.Deserialize<AgentStartAvailabilityDto>(await response.Content.ReadAsStringAsync(), Wire)!;
        (availability.CanStart, availability.Reason, availability.Message).ShouldBe((false, AgentStartBlock.AtCapacity, AgentStartMessages.For(AgentStartBlock.AtCapacity)));
    }

    [Test]
    public async Task Start_WhenTheLimitAnswersAtCapacity_ShouldRefuseAndOpenNoSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var item = await arranged.CreateItemAsync(Api);
        _limits.Fill(arranged.Project.Id);

        using var response = await Api.PostJsonAsync($"api/work-items/{item.Id}/agent-session");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task Availability_WhenTheItemHasALiveSessionAndTheLimitIsFull_ShouldAnswerLiveSession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var item = await arranged.CreateItemAsync(Api);
        using var started = await Api.PostJsonAsync($"api/work-items/{item.Id}/agent-session");
        started.StatusCode.ShouldBe(HttpStatusCode.OK, await started.Content.ReadAsStringAsync());
        _limits.Fill(arranged.Project.Id);

        using var response = await Api.GetAsync($"api/work-items/{item.Id}/agent-session/availability");

        var availability = JsonSerializer.Deserialize<AgentStartAvailabilityDto>(await response.Content.ReadAsStringAsync(), Wire)!;
        availability.Reason.ShouldBe(AgentStartBlock.LiveSession);
    }

    [Test]
    public async Task Start_WhenTheLimitAnswersNull_ShouldOpenASession()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var item = await arranged.CreateItemAsync(Api);

        using var response = await Api.PostJsonAsync($"api/work-items/{item.Id}/agent-session");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await AgentDispatchArrange.SessionsAsync(database, item.Id)).ShouldHaveSingleItem();
    }

    [Test]
    public async Task StartDesign_WhenTheLimitAnswersAtCapacity_ShouldNotAskIt()
    {
        await using var database = await OpenDatabaseAsync();
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var item = await arranged.CreateItemAsync(Api);
        _limits.Fill(arranged.Project.Id);

        var outcome = await Host.Services.GetRequiredService<Application.Features.AgentDispatch.AgentSessionStarter>().StartDesignAsync(
            item.Id, "screen", ShipLean.TestSupport.SeedIds.Users.Joel, "Design it.", CancellationToken.None);

        outcome.Block.ShouldBeNull();
        outcome.SessionId.ShouldNotBeNull();
    }

    private sealed class FullLimits : IAgentStartLimits
    {
        private readonly HashSet<Guid> _fullProjects = [];

        public void Fill(Guid projectId) => _fullProjects.Add(projectId);

        public Task<AgentStartBlock?> CheckAsync(Guid projectId, AgentConnection connection, CancellationToken cancellationToken)
            => Task.FromResult<AgentStartBlock?>(_fullProjects.Contains(projectId) ? AgentStartBlock.AtCapacity : null);
    }
}
