using ShipLean.Application.Plans;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Planning.Capture;

// A plan's arguments as the tree to write. The shape rules have passed by now, so waves parse and titles are there.
// Tag placement is PlanTags': a story its wave: and lane:, a task those plus its own model: and ctx:. The Feature gets no tag:
// the shared branch is a field of its own.
// A task's size is its estimate in a token project (no ctx: tag, and no points) and its ctx: tag in a points project.
public static class CapturePlanMapper
{
    // A stable sort by wave: the stories of one wave keep the order they were sent in. A lane is trimmed (the rules compare
    // trimmed lanes), and a blank one is no lane.
    public static IReadOnlyList<PlannedStory> Sort(CapturePlanInput input)
        => [.. input.Stories!.Select(story => new PlannedStory(story with { Lane = story.Lane?.Trim() is { Length: > 0 } lane ? lane : null }, WaveLabel.Parse(story.Wave!))).OrderBy(planned => planned.Wave)];

    public static IReadOnlyList<WorkItemTreeCreate.Node> Stories(IReadOnlyList<PlannedStory> stories, EstimateUnit unit)
        => [.. stories.Select(planned => new WorkItemTreeCreate.Node(
            WorkItemTypeId.Story, planned.Story.Title!,
            Changes(planned.Story.Description, PlanTags.Format(new PlanTaskTags(Wave: planned.Wave, Lane: planned.Story.Lane))),
            [.. (planned.Story.Tasks ?? []).Select(task => Task(planned, task, unit))]))];

    public static WorkItemTreeCreate.Node NewFeature(CapturePlanInput input, IReadOnlyList<PlannedStory> stories, EstimateUnit unit)
        => new(
            WorkItemTypeId.Feature, input.Feature!.Title!,
            Changes(input.Feature.Description, []) with
            {
                SharedBranch = new FieldSet<string?>(input.SharedBranch),
                Goal = input.Feature.Goal is { } goal ? new FieldSet<string>(goal) : null,
                Measure = input.Feature.Measure is { } measure ? new FieldSet<FeatureMeasure?>(measure.Over(null)) : null,
            },
            Stories(stories, unit));

    private static WorkItemTreeCreate.Node Task(PlannedStory story, CapturePlanTask task, EstimateUnit unit)
    {
        var tokens = unit == EstimateUnit.Tokens;
        var size = task.SizeTokens();
        int? tagged = tokens || size is null ? null : PlanTaskTags.ThousandsOf(size.Value);
        return new(
            WorkItemTypeId.Task, task.Title!,
            Changes(task.Brief, PlanTags.Format(new PlanTaskTags(story.Wave, story.Story.Lane, task.Model, tagged))) with
            {
                Points = !tokens && task.Points is { } points ? new FieldSet<decimal?>(points) : null,
                EstimateTokens = tokens ? new FieldSet<long?>(size) : null,
            },
            []);
    }

    private static WorkItemChanges Changes(string? description, IReadOnlyList<string> tags)
        => new()
        {
            Description = description is null ? null : new FieldSet<string>(description),
            Tags = new FieldSet<IReadOnlyList<string>>(tags),
        };
}
