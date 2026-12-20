using System.Reflection;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ShipLean.Application.Events;
using ShipLean.Application.Features.WorkItemDetails.Comments;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Comments;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Webhooks;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.Demos;

namespace ShipLean.WebApi.Tests.AgentDispatch.RitualSessions;

// A ritual and one session of it (no work item), made with the seeds, on a project and connection of the test's own. The host's bus notes each publish
// at once and pull request linking is counted, so a test can say that a ritual session published one event and linked nothing.
public abstract class RitualSessionFixture : ApiFixture
{
    private TeeProjectEvents _events = null!;

    protected IReadOnlyList<ProjectEvent> Published => _events.Published;

    protected CountingPullRequestLinks Links { get; } = new();

    // The names of the comment store's write calls, so a test can say none was made (a failed write is logged and swallowed, so the table can't tell).
    protected List<string> CommentWrites { get; } = [];

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.RemoveAll<IProjectEvents>();
        services.AddSingleton<IProjectEvents>(provider => _events = new TeeProjectEvents(ActivatorUtilities.CreateInstance<InMemoryProjectEvents>(provider)));
        services.RemoveAll<IPullRequestLinks>();
        services.AddSingleton<IPullRequestLinks>(Links);
        services.RemoveAll<ICommentStore>();
        services.AddScoped<ICommentStore>(provider =>
        {
            var proxy = DispatchProxy.Create<ICommentStore, CommentCalls>();
            ((CommentCalls)(object)proxy).Inner = ActivatorUtilities.CreateInstance<CommentStore>(provider);
            ((CommentCalls)(object)proxy).Note = name =>
            {
                lock (CommentWrites)
                {
                    CommentWrites.Add(name);
                }
            };
            return proxy;
        });
    };

    protected async Task<RitualRun> ArrangeAsync(NpgsqlConnection database, string state = "working", DateTimeOffset? at = null)
    {
        var arranged = await AgentDispatchArrange.CreateAsync(database, Api);
        var connectionId = arranged.ConnectionId!.Value;
        var ritualId = await new RitualSeeds(arranged.Project.Id).InsertAsync(database);
        var sessionId = await AgentSessionSeeds.ForRitual(ritualId, connectionId).WithState(state).WithCreatedAt(at ?? TimeProvider.System.GetUtcNow()).InsertAsync(database);
        return new RitualRun(arranged.Project.Id, ritualId, connectionId, sessionId);
    }

    // Another run of the same ritual, so a test can hold two in the table.
    protected static Task<Guid> AddRunAsync(NpgsqlConnection database, RitualRun run, string state)
        => AgentSessionSeeds.ForRitual(run.RitualId, run.ConnectionId).WithState(state).InsertAsync(database);

    protected async Task ReportAsync(RitualRun run, string type, string? body = "Looking at it.", string? action = null)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAgentReports>().CreateActivityAsync(
            new AgentReporter(run.ConnectionId, "Relay"), new AgentActivityCreate(run.SessionId, type, body, action, null, null, false, null, null));
    }

    protected static Task<string> StateAsync(NpgsqlConnection database, Guid sessionId)
        => database.QuerySingleAsync<string>("SELECT state FROM agent_session WHERE id = @sessionId", new { sessionId });

    protected static async Task<int> CommentsAsync(NpgsqlConnection database, Guid projectId)
        => await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM comment c JOIN work_item w ON w.id = c.work_item_id WHERE w.project_id = @projectId", new { projectId });

    public sealed record RitualRun(Guid ProjectId, Guid RitualId, Guid ConnectionId, Guid SessionId);

    public sealed class CountingPullRequestLinks : IPullRequestLinks
    {
        private readonly List<string> _urls = [];

        public IReadOnlyList<string> Urls
        {
            get
            {
                lock (_urls)
                {
                    return [.. _urls];
                }
            }
        }

        public Task<bool> LinkAsync(Guid workItemId, string url, string? title, string linkedBy, CancellationToken cancellationToken = default)
        {
            lock (_urls)
            {
                _urls.Add(url);
            }

            return Task.FromResult(true);
        }
    }

    public class CommentCalls : DispatchProxy
    {
        public ICommentStore Inner { get; set; } = null!;

        public Action<string> Note { get; set; } = _ => { };

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod!.Name.StartsWith("Add", StringComparison.Ordinal))
            {
                Note(targetMethod.Name);
            }

            try
            {
                return targetMethod.Invoke(Inner, args);
            }
            catch (TargetInvocationException failed) when (failed.InnerException is not null)
            {
                throw failed.InnerException;
            }
        }
    }
}
