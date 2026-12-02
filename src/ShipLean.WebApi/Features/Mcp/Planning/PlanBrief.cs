using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Planning;

// One brief of a plan, for the checks that read briefs: its argument path, how a finding names it (the common brief, or a task
// by its title), its Markdown, and whether it is a task's own brief.
public sealed record PlanBrief(string Field, string Name, string? Markdown, bool IsTask)
{
    public static IEnumerable<PlanBrief> Of(CapturePlanInput plan)
    {
        yield return new PlanBrief("common_brief", "The common brief", plan.CommonBrief, false);
        var stories = plan.Stories ?? [];
        for (var s = 0; s < stories.Count; s++)
        {
            var tasks = stories[s]?.Tasks ?? [];
            for (var t = 0; t < tasks.Count; t++)
            {
                if (tasks[t] is not { } task)
                {
                    continue;
                }
                var field = $"stories[{s}].tasks[{t}].brief";
                var name = string.IsNullOrWhiteSpace(task.Title) ? $"Task {field}" : $"Task \"{task.Title}\"";
                yield return new PlanBrief(field, name, task.Brief, true);
            }
        }
    }
}
