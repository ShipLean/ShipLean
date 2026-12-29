using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Application.Features.WorkItemDetails.Comments;
using ShipLean.Contracts.Comments;

namespace ShipLean.WebApi.Tests.Mcp.Planning.Reports;

// report_task when the report comment can't be written: the comment and the state move share one transaction, so the task
// stays where it was (SHIP-2440). A host of its own, since the comment store is replaced.
[TestFixture]
public class ReportTaskCommentRefusedTests : ReportTestBase
{
    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.Replace(ServiceDescriptor.Scoped<ICommentStore>(sp => new RefusingInTransactionCommentStore(ActivatorUtilities.CreateInstance<CommentStore>(sp))));
    };

    [OneTimeSetUp]
    public Task Seed() => SeedPlanAsync();

    [Test]
    public async Task ReportTask_CommentRefused_ShouldLeaveTheTaskInItsState()
    {
        var task = NextTask();
        await PickUpAsync(task);
        var before = await RevisionOfAsync(task);

        var reply = await ReportAsync($$"""{"item":"{{task}}","status":"done",{{TestsRun}},"context_used_k":50,"context_measured":true}""");

        reply.IsToolError().ShouldBeTrue();
        (await ContextRowsOfAsync(task)).ShouldBeEmpty();
        (await StateOfAsync(task)).ShouldBe("Active");
        (await RevisionOfAsync(task)).ShouldBe(before);
        (await CommentsOfAsync(task)).ShouldBeEmpty();
    }

    private async Task<int> RevisionOfAsync(string key)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<int>("SELECT revision FROM work_item WHERE key = @key", new { key });
    }
}
