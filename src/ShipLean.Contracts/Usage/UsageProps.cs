using System.Reflection;

namespace ShipLean.Contracts.Usage;

// The extra property keys an event may carry. The standard properties are not here: the dispatcher derives them from the record.
public static class UsageProps
{
    public const string Screen = "screen";
    public const string Board = "board";
    public const string Provider = "provider";
    public const string Count = "count";

    // The type of the agent connection made, on instance.agent_connection_created: "linear-compatible" or "cursor-cloud".
    public const string ConnectionType = "connection_type";

    // The kind of the attachment an attachment.viewed is for (markdown, image, video or file).
    public const string AttachmentKind = "attachment_kind";

    // A backlog column sort, on backlog.sorted: the column id and asc / desc / off.
    public const string Column = "column";
    public const string Direction = "direction";

    // The Health a board was filtered to, on board.health_filtered: onTrack, atRisk, blocked, none (Not set) or any (the filter cleared).
    public const string Health = "health";

    // The board a Filter control was opened on, on board.filter_opened, a tag filter started on, on board.tag_filtered, or the Display tags checkbox changed on, on board.tags_displayed: features, stories or epics.
    public const string Level = "level";

    // The backlog mode (list, planning or tree) on screen.viewed for a backlog screen, so a mode's views compare with the page's.
    public const string Mode = "mode";

    // The SPA's width class (UsageViewports), on every event of a web request that sent a valid ViewportHeader.
    public const string Viewport = "viewport";

    // The client being connected, on agent.connected / agent.consent_denied; cut to 64 characters.
    public const string AgentName = "agent_name";

    // Whether a delivered sprint demo could read the project's analytics, on sprint_demo.delivered: one of DemoAnalytics (read, unreachable,
    // notSetUp or notReported).
    public const string Analytics = "analytics";

    // How a work item was moved (MoveMethods) on work_item.moved, or how the user signed in (SignInMethods) on auth.signed_in.
    public const string Method = "method";

    // What started a backup run, on backup.run_finished: "scheduled" or "manual". A ritual's run uses it too, on ritual.run_started:
    // "schedule" or "manual".
    public const string Trigger = "trigger";

    // How a decision was answered, on decision.confirmed / decision.changed: recommended, alternative or own.
    public const string AnswerKind = "answer_kind";

    // How an opted-in MCP tool call got its arguments: "payload" (uploaded with create_payload_upload) or "inline".
    public const string Input = "input";

    // Why a device session ended, on device_session.ended: one of DeviceSessionEndReasons. A ritual's run uses it too, on
    // ritual.run_started when the run was skipped or blocked: the reason in camelCase (stillRunning, noConnection and so on).
    public const string Reason = "reason";

    // Where a Feature timeline was opened from, on timeline.opened: "feature" (Open timeline on the Feature page) or "link". On board.tag_filtered, where a tag filter started: "menu" (the Tags menu) or "card" (a click on a card's tag). On board.opened_from_item, where the link was: "epicFields", "featureFields", "featureStories" or "taskBoards" (a row of the Task boards page).
    public const string From = "from";

    // Where a time zone came from, on profile.time_zone_set: "browser" (the first-load capture) or "profile". Not "source":
    // that is a standard property (the action's name) and wins over an extra key of the same name.
    public const string ZoneSource = "zone_source";

    // The work item's type, on get_work_item's event, so calls on Features can be counted against feature_timeline calls.
    public const string ItemType = "item_type";

    // Which sheet was opened on the Themes tab, on retro.theme_sheet_opened: "theme" (one theme's sheet) or "unthemed" (the sheet of the points with no theme).
    public const string Sheet = "sheet";

    // Which Inspection view was shown, on inspection_metrics.viewed: overview, leadtime, period, quality, cost or json.
    public const string View = "view";

    // Which kind of sprint was opened on Inspection, on inspection_metrics.period_opened: finished or running.
    public const string Period = "period";

    // Which built-in prompt (its camelCase key) a prompts.* event is about.
    public const string Prompt = "prompt";

    // Whether the version saved on the web has files, on prompt.saved: true or false.
    public const string HasFiles = "has_files";

    // Whether a save of a version with a waiting built-in change was ticked as having taken it in, on prompt.saved: true or false.
    public const string TookIn = "took_in";

    // The mode of the agent session that finished (implement, propose, demo, design or ritual), on agent_session.finished, so a
    // ritual's runs compare with sessions on work items.
    public const string AgentMode = "agent_mode";

    // Why an agent session ended, on agent_session.finished: one of AgentEndReasons.
    public const string EndReason = "end_reason";

    // Whether the switch was turned on, on meetings.setting_changed and sprints.setting_changed: true (Meetings or sprints turned on) or false (turned off). On board.tags_displayed, what the Display tags checkbox became.
    public const string Enabled = "enabled";

    // The estimate unit a project was switched to, on estimate_unit.setting_changed: points or tokens.
    public const string To = "to";

    // Whether a file was uploaded as a screen mock-up, on attachment.added from the web: true or false.
    public const string ScreenMockup = "screen_mockup";

    // Whether a video published with publish_video got its custom thumbnail, and whether it was added to its playlist, on item_video.youtube_sent
    // (published sends only; false also when none was asked for). Thumbnail is on sprint_demo.youtube_sent and feature_demo.youtube_sent too.
    public const string Thumbnail = "thumbnail";
    public const string Playlist = "playlist";

    // Which kind of video an item_video.youtube_deleted or youtube_visibility_changed was about: "itemVideo", "sprintDemo" or "featureDemo" (a replaced demo
    // counts as its demo).
    public const string VideoKind = "video_kind";

    // How long a queued commit waited in the commit queue, in whole seconds, on task_commits.queue_resolved.
    public const string WaitSeconds = "wait_seconds";

    // What an answer was recorded as, on design_review.answer_confirmed: "decision", "question" or "none".
    public const string Recorded = "recorded";

    // The kind of the demo asset a project_demo.asset_downloaded is for (a DemoAssetKind in camelCase: music, voice, logo, image, font, clip or other).
    public const string AssetKind = "asset_kind";

    // Whether the comment's author uploaded the design version it was written on, on design_review.comment_added.
    public const string ByUploader = "by_uploader";

    // Whether the comment had been resolved by the agent before it was reopened, on design_review.comment_reopened.
    public const string ResolvedByAgent = "resolved_by_agent";

    // How an automation run ended (an AutomationEndReason in camelCase) and its place in a chain (1 for a person's move), on
    // automation.finished.
    public const string AutomationOutcome = "automation_outcome";
    public const string ChainDepth = "chain_depth";

    // bool: whether the event's project has sprints on. The dispatcher stamps it on every event with a project; project.created
    // sets it itself, to say how the project started.
    public const string SprintsEnabled = "sprints_enabled";

    public static readonly IReadOnlySet<string> All = typeof(UsageProps)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.IsLiteral)
        .Select(f => (string)f.GetRawConstantValue()!)
        .ToHashSet(StringComparer.Ordinal);
}
