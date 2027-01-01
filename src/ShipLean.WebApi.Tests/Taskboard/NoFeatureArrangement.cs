using System.Net;
using Dapper;
using Npgsql;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Views;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Taskboard;

// A project of its own, so nothing else in it is without a Feature, holding the cases the Task boards list and the No
// Feature board must agree on. Summary is what both reads answer for it. Only Joel is a member.
//
// Counted, as stories and bugs (4 in total, 17 points):
//   Story        parentless, Active, 5 points: in progress.
//   Bug          parentless, Closed, 2 points: closed.
//   ResolvedBug  parentless, Resolved, 4 points: in progress, because in progress is category InProgress or Resolved.
//   StoryUnderRemovedFeature  New, 6 points: not started. A Removed parent counts as no parent.
// Counted, as loose tasks (2):
//   LooseTask    parentless; its old sprint doesn't matter.
//   TaskUnderRemovedStory     a Removed parent counts as no parent.
// Not counted:
//   Feature and StoryUnderFeature (3 points): the story has a Feature, so it is on that Feature's board.
//   StoryTask (1 point): a task under a parentless story is on the board in that story's row; it isn't loose, and a task's
//     points never count.
//   TaskOfStoryUnderRemovedFeature (7 points): the same, as its story is now one of the parentless ones.
//   RemovedFeature: a Feature is never a story or bug, and Removed is not unfinished, so it is on no list either.
//   RemovedStory (13 points): Removed.
//   ActionItem: action items are on neither read.
//   NestedRemovedFeature, under Feature, and NestedStory (11 points) with NestedTask: a live Feature is above the story, so it
//     is on that Feature's board, though its own parent is Removed.
//   TriageStory (14 points) with TriageTask, and TriageBug: parentless, but in an intake state.
// The schema allows no task directly under a Feature, so the task "under a Removed Feature" sits under its story.
public sealed record NoFeatureArrangement(
    Guid ProjectId, Guid Feature, Guid StoryUnderFeature, Guid Story, Guid StoryTask, Guid Bug, Guid ResolvedBug, Guid LooseTask,
    Guid OldSprint, Guid RemovedFeature, Guid StoryUnderRemovedFeature, Guid TaskOfStoryUnderRemovedFeature, Guid RemovedStory,
    Guid TaskUnderRemovedStory, Guid ActionItem, Guid NestedRemovedFeature, Guid NestedStory, Guid NestedTask, Guid TriageStory,
    Guid TriageTask, Guid TriageBug)
{
    public static NoFeatureSummaryDto Summary { get; } = new(1, 2, 4, 2, 9, 17, 2);

    public static async Task<NoFeatureArrangement> InsertAsync(ApiClient api, NpgsqlConnection connection, string key)
    {
        using var response = await api.PostJsonAsync("api/projects", new ProjectCreate($"No Feature {key}", key, null, [], [1, 2, 3, 4, 5], null));
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var project = (await response.ReadAsync<ProjectDto>()).Id;
        WorkItemBuilder Item(string type, string title) => new WorkItemBuilder(project).WithType(type).WithTitle(title);

        var sprint = Guid.NewGuid();
        await connection.ExecuteAsync(
            "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@sprint, @project, 'Old sprint', '2020-01-06', '2020-01-17')",
            new { sprint, project });
        var feature = await Item("feature", "Checkout").InsertAsync(connection);
        var under = await Item("story", "Under a Feature").WithParent(feature).WithPoints(3).InsertAsync(connection);
        var story = await Item("story", "Loose story").WithStateNamed("Active").WithPoints(5).InsertAsync(connection);
        var storyTask = await Item("task", "Task of the loose story").WithParent(story).WithPoints(1).InsertAsync(connection);
        var bug = await Item("bug", "Loose bug").WithStateNamed("Closed").WithPoints(2).InsertAsync(connection);
        var resolved = await Item("bug", "Resolved loose bug").WithStateNamed("Resolved").WithPoints(4).InsertAsync(connection);
        var loose = await Item("task", "Loose task").WithSprint(sprint).WithPoints(8).InsertAsync(connection);
        var removed = await Item("story", "Removed story").WithStateNamed("Removed").WithPoints(13).InsertAsync(connection);
        var removedTask = await Item("task", "Task of the removed story").WithParent(removed).InsertAsync(connection);
        var removedFeature = await Item("feature", "Removed feature").WithStateNamed("Removed").InsertAsync(connection);
        var orphan = await Item("story", "Under a removed Feature").WithParent(removedFeature).WithPoints(6).InsertAsync(connection);
        var orphanTask = await Item("task", "Task under a removed Feature's story").WithParent(orphan).WithPoints(7).InsertAsync(connection);
        var action = await Item("action", "Action item").InsertAsync(connection);
        var nestedRemoved = await Item("feature", "Removed feature under a live one").WithParent(feature).WithStateNamed("Removed").InsertAsync(connection);
        var nested = await Item("story", "Under it").WithParent(nestedRemoved).WithPoints(11).InsertAsync(connection);
        var nestedTask = await Item("task", "Task under it").WithParent(nested).InsertAsync(connection);
        // Sorted last, so that an item arranged without a state doesn't start in Triage.
        await connection.ExecuteAsync(
            """
            INSERT INTO state (id, project_id, type, name, category, sort_order, is_intake)
            SELECT gen_random_uuid(), @project, type, 'Triage', 'proposed', 100, true FROM unnest(ARRAY['story', 'bug']) AS type
            """,
            new { project });
        var triageStory = await Item("story", "Story in Triage").WithStateNamed("Triage").WithPoints(14).InsertAsync(connection);
        var triageTask = await Item("task", "Task of the story in Triage").WithParent(triageStory).InsertAsync(connection);
        var triageBug = await Item("bug", "Bug in Triage").WithStateNamed("Triage").InsertAsync(connection);
        return new NoFeatureArrangement(
            project, feature, under, story, storyTask, bug, resolved, loose, sprint, removedFeature, orphan, orphanTask, removed,
            removedTask, action, nestedRemoved, nested, nestedTask, triageStory, triageTask, triageBug);
    }
}
