using Agoda.IoC.Core;
using ShipLean.Contracts;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Views;

namespace ShipLean.Application.Fakes.Taskboard;

// TODO: replace with the real read of the project's unfinished Features and its work with no Feature.
[RegisterPerRequest]
public sealed class FakeTaskBoards(IProjectAccess access)
{
    public static readonly NoFeatureSummaryDto NoFeature = new(0, 0, 1, 0, 0, 2, 2);

    public async Task<TaskBoardsDto> GetAsync(Guid projectId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        var active = new StateRef(new Guid("0fa4e000-0000-7000-8000-000000000001"), "Active", StateCategory.InProgress);
        return new TaskBoardsDto([new TaskBoardFeatureDto("SHIP-101", "Checkout v2", active, 0, 4, 2, 8, 13, 5, 26)], NoFeature);
    }
}
