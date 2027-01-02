using System.Reflection;
using ModelContextProtocol.Server;
using ShipLean.WebApi.Features.Mcp.Contracts;

namespace ShipLean.UnitTest.Mcp;

// K2: a new MCP tool must be classified here, and a tool that lists items must be in the BAU sweep, so a new list surface cannot leak a bau item unseen.
[TestFixture]
public class BauToolCoverageTests
{
    private const string SweepPath = "src/ShipLean.WebApi.Tests/WorkItems/Bau/BauHiddenSweepTests.cs";

    private enum Kind
    {
        ListsItems,
        ByKeyOnly,
        NoItems,
    }

    private static readonly Dictionary<string, Kind> Classified = new()
    {
        ["search"] = Kind.ListsItems,
        ["whats_changed_since"] = Kind.ListsItems,
        ["find_work_to_pick_up"] = Kind.ListsItems,
        ["review_backlog"] = Kind.ListsItems,
        ["plan_sprint"] = Kind.ListsItems,
        ["end_sprint"] = Kind.ListsItems,
        ["sprint_status"] = Kind.ListsItems,
        ["sprint_review"] = Kind.ListsItems,
        ["feature_progress"] = Kind.ListsItems,
        ["inspection_metrics"] = Kind.ListsItems,
        ["get_work_item"] = Kind.ByKeyOnly,
        ["get_agent_session"] = Kind.ByKeyOnly,
        ["attach_run_log"] = Kind.NoItems,
        ["feature_timeline"] = Kind.ByKeyOnly,
        ["log_review"] = Kind.ByKeyOnly,
        ["read_attachment"] = Kind.ByKeyOnly,
        ["list_runs"] = Kind.ByKeyOnly,
        ["get_run"] = Kind.ByKeyOnly,
        ["agent_setup"] = Kind.ByKeyOnly,
        ["get_brief"] = Kind.ByKeyOnly,
        ["plan_status"] = Kind.ByKeyOnly,
        ["refine_work_item"] = Kind.ByKeyOnly,
        ["comment"] = Kind.ByKeyOnly,
        ["link"] = Kind.ByKeyOnly,
        ["get_meeting"] = Kind.ByKeyOnly,
        ["add_commits"] = Kind.ByKeyOnly,
        ["set_status"] = Kind.ByKeyOnly,
        ["pick_up"] = Kind.ByKeyOnly,
        ["update_progress"] = Kind.ByKeyOnly,
        ["hand_back"] = Kind.ByKeyOnly,
        ["report_task"] = Kind.ByKeyOnly,
        ["report_link_state"] = Kind.ByKeyOnly,
        ["attach_markdown"] = Kind.ByKeyOnly,
        ["attach_file"] = Kind.ByKeyOnly,
        ["break_down"] = Kind.ByKeyOnly,
        ["move_to_sprint"] = Kind.ByKeyOnly,
        ["reorder"] = Kind.ByKeyOnly,
        ["capture_work"] = Kind.ByKeyOnly,
        ["capture_plan"] = Kind.ByKeyOnly,
        ["create_feature"] = Kind.ByKeyOnly,
        ["decide_retro_actions"] = Kind.ByKeyOnly,
        ["decide_theme_merges"] = Kind.ByKeyOnly,
        ["record_retro_analysis"] = Kind.ByKeyOnly,
        ["record_decisions"] = Kind.ByKeyOnly,
        ["ask"] = Kind.ByKeyOnly,
        ["answer_decision"] = Kind.ByKeyOnly,
        ["answer_question"] = Kind.ByKeyOnly,
        ["create_sprint"] = Kind.NoItems,
        ["add_meeting"] = Kind.NoItems,
        ["create_sprint_demo"] = Kind.NoItems,
        ["list_projects"] = Kind.NoItems,
        ["create_feature_demo"] = Kind.ByKeyOnly,
        // Lists finished Features only; a Feature is never a bau item or a meeting.
        ["list_feature_demos"] = Kind.ListsItems,
        // Names no project and no item: it lists commit links and sets their times, instance admins only.
        ["backfill_commit_times"] = Kind.NoItems,
        ["planning_guide"] = Kind.NoItems,
        ["list_retrospectives"] = Kind.NoItems,
        ["export_retro_points"] = Kind.NoItems,
        ["get_retro_analysis"] = Kind.NoItems,
        ["log_retrospective"] = Kind.NoItems,
        ["create_payload_upload"] = Kind.NoItems,
        ["prompts"] = Kind.NoItems,
        ["save_prompt"] = Kind.NoItems,
        ["use_prompt_version"] = Kind.NoItems,
        ["keep_prompt"] = Kind.NoItems,
        // Takes an item only to record it on the open; returns none.
        ["prompt_file"] = Kind.NoItems,
        // Counts items per state, and only for the types that are not hidden.
        ["project_settings"] = Kind.NoItems,
        ["update_project_settings"] = Kind.NoItems,
        ["check_youtube_channel"] = Kind.NoItems,
        // Names a ritual, never a work item.
        ["create_ritual"] = Kind.NoItems,
        ["publish_video"] = Kind.ByKeyOnly,
        ["delete_video"] = Kind.ByKeyOnly,
        ["set_video_visibility"] = Kind.ByKeyOnly,
        // Lists meetings, never work items.
        ["list_meetings"] = Kind.NoItems,
        ["update_meeting"] = Kind.ByKeyOnly,
        ["mark_attachment"] = Kind.ByKeyOnly,
        // Lists Features with marked files; a Feature is never a bau item or a meeting.
        ["design_mockups"] = Kind.ListsItems,
        // Reads the project's repository; it lists no work items.
        ["design_system"] = Kind.NoItems,
        // Names no work item: it lists and saves a project's demo assets.
        ["demo_assets"] = Kind.NoItems,
        ["save_demo_asset"] = Kind.NoItems,
        // Reads (and replies on) one design on one Feature by key; a Feature is never a bau item.
        ["design_review"] = Kind.ByKeyOnly,
        ["reply_to_design"] = Kind.ByKeyOnly,
        // Count events from other apps, never work items.
        ["findings_guide"] = Kind.NoItems,
        ["findings_report"] = Kind.NoItems,
    };

    private static IReadOnlyList<string> ToolNames()
        => [.. typeof(McpScopeAttribute).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Select(method => method.GetCustomAttribute<McpServerToolAttribute>()?.Name)
            .OfType<string>()
            .Order(StringComparer.Ordinal)];

    [Test]
    public void EveryMcpTool_ShouldBeClassified()
    {
        var names = ToolNames();

        names.Where(name => !Classified.ContainsKey(name)).ShouldBeEmpty("Classify these tools in BauToolCoverageTests (ListsItems tools also go in BauHiddenSweepTests)");
        Classified.Keys.Where(name => !names.Contains(name)).ShouldBeEmpty("These classified tools no longer exist");
        names.Count.ShouldBe(Classified.Count);
    }

    [Test]
    public void EveryToolThatListsItems_ShouldBeCalledInTheSweep()
    {
        var sweep = File.ReadAllText(Path.Combine(RepoRoot(), SweepPath));

        Classified.Where(pair => pair.Value == Kind.ListsItems).Select(pair => pair.Key)
            .Where(name => !sweep.Contains($"\"{name}\"", StringComparison.Ordinal))
            .ShouldBeEmpty("These tools list items but BauHiddenSweepTests never calls them");
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, SweepPath)))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new FileNotFoundException(SweepPath);
    }
}
