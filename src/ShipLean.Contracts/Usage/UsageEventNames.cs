using System.Reflection;

namespace ShipLean.Contracts.Usage;

// The event catalogue. Names match ^[a-z]+(_[a-z]+)*\.[a-z]+(_[a-z]+)*$ and are at most 50 characters (Umami's limit).
// analytics.test is not here: it never goes through Track.
public static class UsageEventNames
{
    public const string AuthSignedIn = "auth.signed_in";
    public const string AuthSignedOut = "auth.signed_out";
    public const string AuthPasswordChanged = "auth.password_changed";
    public const string AuthOtherSessionsSignedOut = "auth.other_sessions_signed_out";
    public const string DeviceSessionCreated = "device_session.created";
    public const string DeviceSessionEnded = "device_session.ended";
    public const string AgentConnected = "agent.connected";
    public const string AgentConsentDenied = "agent.consent_denied";
    public const string AgentRevoked = "agent.revoked";
    public const string AgentSessionStarted = "agent_session.started";
    public const string AgentSessionStopped = "agent_session.stopped";
    public const string AgentSessionOpened = "agent_session.opened";
    public const string AgentSessionFinished = "agent_session.finished";
    public const string AgentSessionViewed = "agent_session.viewed";
    public const string AgentSessionRunLogUploaded = "agent_session.run_log_uploaded";
    public const string ProjectCreated = "project.created";
    public const string ProjectJoined = "project.joined";
    public const string ProjectLeft = "project.left";
    public const string ProjectSettingsChanged = "project.settings_changed";
    public const string ProjectForecastChanged = "project.forecast_changed";
    public const string ProjectsListed = "projects.listed";
    public const string WorkItemCreated = "work_item.created";
    public const string WorkCaptured = "work.captured";
    public const string WorkItemBrokenDown = "work_item.broken_down";
    public const string WorkItemViewed = "work_item.viewed";
    public const string WorkItemUpdated = "work_item.updated";
    public const string WorkItemStatusSet = "work_item.status_set";
    public const string WorkItemStatusConfirmed = "work_item.status_confirmed";
    public const string WorkItemProgressUpdated = "work_item.progress_updated";
    public const string WorkItemMoved = "work_item.moved";
    public const string WorkItemMovedToSprint = "work_item.moved_to_sprint";
    public const string WorkItemReordered = "work_item.reordered";
    public const string WorkItemRemoved = "work_item.removed";
    public const string TaskPickedUp = "task.picked_up";
    public const string TaskHandedBack = "task.handed_back";
    public const string TaskReported = "task.reported";
    public const string PickupListed = "pickup.listed";
    public const string BriefViewed = "brief.viewed";
    public const string PlanCaptured = "plan.captured";
    public const string PlanStatusViewed = "plan.status_viewed";
    public const string PlanningGuideViewed = "planning_guide.viewed";
    public const string FeatureProgressViewed = "feature.progress_viewed";
    public const string BacklogReviewed = "backlog.reviewed";
    public const string BacklogBulkWritten = "backlog.bulk_written";
    public const string BacklogItemsAdded = "backlog.items_added";
    public const string BacklogSorted = "backlog.sorted";
    public const string ChangesViewed = "changes.viewed";
    public const string SearchPerformed = "search.performed";
    public const string CommentAdded = "comment.added";
    public const string CommentEdited = "comment.edited";
    public const string CommentSuperseded = "comment.superseded";
    public const string CommentArchived = "comment.archived";
    public const string AttachmentAdded = "attachment.added";
    public const string AttachmentViewed = "attachment.viewed";
    public const string AttachmentVideoPlayed = "attachment.video_played";
    public const string AttachmentArchived = "attachment.archived";
    public const string PayloadUploadIssued = "payload_upload.issued";
    public const string LinkAdded = "link.added";
    public const string LinkStateReported = "link.state_reported";
    public const string LinkCardAdded = "link_card.added";
    public const string LinkCardEdited = "link_card.edited";
    public const string LinkCardArchived = "link_card.archived";
    public const string LinkCardRefreshed = "link_card.refreshed";
    public const string TaskChangesViewed = "task_changes.viewed";
    public const string TaskCommitsAdded = "task_commits.added";
    public const string TaskCommitsQueued = "task_commits.queued";
    public const string TaskCommitsQueueResolved = "task_commits.queue_resolved";
    public const string CodeCommentAdded = "code_comment.added";
    public const string CodeCommentReplied = "code_comment.replied";
    public const string CodeCommentResolved = "code_comment.resolved";
    public const string TaskChangesApproved = "task_changes.approved";
    public const string TaskChangesRequested = "task_changes.requested";
    public const string SprintCreated = "sprint.created";
    public const string SprintPlanned = "sprint.planned";
    public const string SprintUpdated = "sprint.updated";
    public const string SprintDeleted = "sprint.deleted";
    public const string SprintCapacityChanged = "sprint.capacity_changed";
    public const string SprintEnded = "sprint.ended";
    public const string SprintRolledOver = "sprint.rolled_over";
    public const string SprintStatusViewed = "sprint.status_viewed";
    public const string SprintReviewed = "sprint.reviewed";
    public const string BoardSettingsChanged = "board.settings_changed";
    public const string BoardFilterOpened = "board.filter_opened";
    public const string BoardHealthFiltered = "board.health_filtered";
    public const string BoardTagFiltered = "board.tag_filtered";
    public const string BoardTagsDisplayed = "board.tags_displayed";
    public const string BoardOpenedFromItem = "board.opened_from_item";
    public const string RetroPointAdded = "retro.point_added";
    public const string RetroListed = "retro.listed";
    public const string RetroSearched = "retro.searched";
    public const string RetroPointArchived = "retro.point_archived";
    public const string RetroPointMoved = "retro.point_moved";
    public const string RetroActionCreated = "retro.action_created";
    public const string RetroActionPointsAdded = "retro.action_points_added";
    public const string RetroActionUpdated = "retro.action_updated";
    public const string RetroThemesMerged = "retro.themes_merged";
    public const string RetroThemeRenamed = "retro.theme_renamed";
    public const string RetroPointNotNeeded = "retro.point_not_needed";
    public const string RetroNotNeededUndone = "retro.not_needed_undone";
    public const string RetroMergeKeptApart = "retro.merge_kept_apart";
    public const string RetroThemeSheetOpened = "retro.theme_sheet_opened";
    public const string RetroActionsDecided = "retro.actions_decided";
    public const string RetroMergesDecided = "retro.merges_decided";
    public const string RetroPointsExported = "retro.points_exported";
    public const string RetroAnalysisRecorded = "retro.analysis_recorded";
    public const string RetroAnalysisViewed = "retro.analysis_viewed";

    // Decisions and questions on work items (SHIP-922). decision.answered is an MCP answer_decision; on the web a confirm or change
    // is decision.confirmed or decision.changed (self-emitted with count and answer_kind), so an answer counts once.
    public const string DecisionRecorded = "decision.recorded";
    public const string DecisionAnswered = "decision.answered";
    public const string DecisionConfirmed = "decision.confirmed";
    public const string DecisionChanged = "decision.changed";
    public const string DecisionWithdrawn = "decision.withdrawn";
    public const string DecisionDiscussed = "decision.discussed";
    public const string QuestionAsked = "question.asked";
    public const string QuestionAnswered = "question.answered";
    public const string QuestionWithdrawn = "question.withdrawn";

    // A Feature's goal or measure saved from a screen (SHIP-3322). The three are counted the same way, off the work item
    // PATCH that also counts as work_item.updated, so the measure can be set against the goal on the same page.
    public const string FeatureGoalSaved = "feature.goal_saved";
    public const string FeatureMeasureSaved = "feature.measure_saved";
    public const string FeatureMeasureResultSaved = "feature.measure_result_saved";

    // The phone app's screens (SHIP-916 N3, SHIP-926 K5). Setting a Feature's health is a work item PATCH, tracked as
    // work_item.updated, so it has no name here.
    public const string RetroPointSupported = "retro.point_supported";
    public const string RetroPointUnsupported = "retro.point_unsupported";
    public const string FeatureDigestSeen = "feature.digest_seen";
    public const string MentionSeen = "mention.seen";
    public const string MentionReplied = "mention.replied";

    // The Feature timeline (SHIP-1465 D14, D20). timeline.opened and timeline.bar_selected are self-emitted by the page's reports;
    // feature.timeline_viewed is the MCP tool feature_timeline and review.logged the MCP tool log_review.
    public const string TimelineOpened = "timeline.opened";
    public const string TimelineBarSelected = "timeline.bar_selected";

    // A same-project ticket key opened from a story or task description. Self-emitted by that click. Read per week
    // against screen.viewed for the workItem screen. It carries no key and no description text.
    public const string DescriptionTicketOpened = "description.ticket_opened";
    public const string FeatureTimelineViewed = "feature.timeline_viewed";
    public const string ReviewLogged = "review.logged";

    // Inspection's lead time (SHIP-1398 K11). viewed, period_opened and task_opened are self-emitted by the page's reports;
    // tool_read is the MCP tool inspection_metrics and commit_times_backfilled the temporary MCP tool backfill_commit_times.
    public const string InspectionMetricsViewed = "inspection_metrics.viewed";
    public const string InspectionMetricsPeriodOpened = "inspection_metrics.period_opened";
    public const string InspectionMetricsTaskOpened = "inspection_metrics.task_opened";
    public const string InspectionMetricsToolRead = "inspection_metrics.tool_read";
    public const string InspectionMetricsCommitTimesBackfilled = "inspection_metrics.commit_times_backfilled";

    // Prompts (SHIP-744 C9). prompts.opened is self-emitted by the tab's report, prompt.customize_opened by the Customize report,
    // prompt.saved and prompt.update_applied by the save (by its source); the other three are tracked by their action.
    public const string PromptsOpened = "prompts.opened";
    public const string PromptCustomizeOpened = "prompt.customize_opened";
    // A prompt opened from the Ways of working header search (SHIP-2280 D17), self-emitted by its report.
    public const string PromptsSearchPicked = "prompts.search_picked";
    public const string PromptSaved = "prompt.saved";
    public const string PromptUpdateApplied = "prompt.update_applied";
    public const string PromptBuiltInUsed = "prompt.built_in_used";
    public const string PromptVersionRestored = "prompt.version_restored";
    public const string PromptUpdateKept = "prompt.update_kept";

    // Prompts over MCP (SHIP-2231 C5): the tools prompts, save_prompt, use_prompt_version and keep_prompt. An applied save, pointer move or
    // keep also self-emits the web event above (prompt.saved, prompt.built_in_used, prompt.version_restored, prompt.update_kept) with surface mcp.
    public const string PromptsMcpRead = "prompts.mcp_read";
    public const string PromptMcpSaveCalled = "prompt.mcp_save_called";
    public const string PromptMcpVersionUsed = "prompt.mcp_version_used";
    public const string PromptFileOpened = "prompt.file_opened";
    public const string PromptMcpKeepCalled = "prompt.mcp_keep_called";

    // Project settings over MCP: the tools project_settings, update_project_settings and check_youtube_channel. An applied change also self-emits
    // the event the settings page counts (project.settings_changed, project_youtube.changed and the like) with surface mcp.
    public const string ProjectSettingsMcpRead = "project_settings.mcp_read";
    public const string ProjectSettingsMcpUpdateCalled = "project_settings.mcp_update_called";
    public const string ProjectYouTubeMcpCheckCalled = "project_youtube.mcp_check_called";

    public const string ImportStarted = "import.started";
    public const string ImportJobChanged = "import.job_changed";
    public const string ImportJiraConnected = "import.jira_connected";
    public const string ImportCompleted = "import.completed";
    public const string ImportFailed = "import.failed";
    public const string WebhookReceived = "webhook.received";
    public const string ProfileUpdated = "profile.updated";
    public const string ProfilePhotoChanged = "profile.photo_changed";
    public const string ProfileTimeZoneSet = "profile.time_zone_set";
    public const string InstanceSettingsChanged = "instance.settings_changed";
    public const string InstanceIntegrationsChanged = "instance.integrations_changed";
    public const string InstanceAnalyticsChanged = "instance.analytics_changed";
    public const string InstanceAgentConnectionCreated = "instance.agent_connection_created";
    public const string InstanceAgentConnectionChanged = "instance.agent_connection_changed";
    public const string InstanceAgentConnectionTested = "instance.agent_connection_tested";
    public const string InstanceAgentRunOpened = "instance.agent_run_opened";
    public const string InstanceUserAdded = "instance.user_added";
    public const string InstanceUserChanged = "instance.user_changed";
    public const string InstanceSearchReindexed = "instance.search_reindexed";
    public const string ScreenViewed = "screen.viewed";
    public const string InspectionSectionSeen = "inspection.section_seen";
    public const string InspectionRunOpened = "inspection.run_opened";
    public const string InspectionRowSelected = "inspection.row_selected";
    public const string InspectionZoomed = "inspection.zoomed";
    public const string InspectionErrorsOnly = "inspection.errors_only";
    public const string InspectionAgentSetupViewed = "inspection.agent_setup_viewed";
    public const string InspectionRunsListed = "inspection.runs_listed";
    public const string InspectionRunViewed = "inspection.run_viewed";
    public const string SprintDemoCreated = "sprint_demo.created";
    public const string SprintDemoHeldForAnalysis = "sprint_demo.held_for_analysis";

    // The system event of a delivered demo, one per committed delivery, so deliveries compare with sprint_demo.created over the same weeks.
    public const string SprintDemoDelivered = "sprint_demo.delivered";

    // The publisher's system event, one per send of a demo to YouTube, Ok or Error, as item_video.youtube_sent is for a video published from a work item.
    public const string SprintDemoYouTubeSent = "sprint_demo.youtube_sent";
    public const string SprintDemoYouTubeRetried = "sprint_demo.youtube_retried";

    // A finished Feature's demo, the same moments as a sprint's, so the two compare over the same weeks.
    public const string FeatureDemoCreated = "feature_demo.created";
    public const string FeatureDemoHeldForAnalysis = "feature_demo.held_for_analysis";
    public const string FeatureDemoDelivered = "feature_demo.delivered";
    public const string FeatureDemoYouTubeSent = "feature_demo.youtube_sent";
    public const string FeatureDemoYouTubeRetried = "feature_demo.youtube_retried";
    public const string FeatureDemosListed = "feature_demo.listed";

    // Videos published from a work item (publish_video). publish_called counts every call, preview and apply; youtube_sent is the publisher's system
    // event, one per send, Ok or Error, so sends compare with calls and with sprint_demo.created over the same weeks.
    public const string ItemVideoPublishCalled = "item_video.publish_called";
    public const string ItemVideoYouTubeSent = "item_video.youtube_sent";
    public const string ItemVideoYouTubeRetried = "item_video.youtube_retried";

    // Deleting a published video and changing who can watch it (delete_video, set_video_visibility). *_called counts every call, preview and apply;
    // youtube_deleted and youtube_visibility_changed are one per applied call that reached YouTube, so they compare with youtube_sent over the same weeks.
    public const string ItemVideoDeleteCalled = "item_video.delete_called";
    public const string ItemVideoVisibilityCalled = "item_video.visibility_called";
    public const string ItemVideoYouTubeDeleted = "item_video.youtube_deleted";
    public const string ItemVideoYouTubeVisibilityChanged = "item_video.youtube_visibility_changed";
    public const string ProjectDemoSettingsChanged = "project_demo.settings_changed";
    public const string IssueIntakeSettingsChanged = "issue_intake.settings_changed";
    public const string ProjectDemoBrandChanged = "project_demo.brand_changed";
    public const string ProjectDemoAssetChanged = "project_demo.asset_changed";
    public const string ProjectDemoAssetsListed = "project_demo.assets_listed";
    public const string ProjectDemoAssetMcpSaveCalled = "project_demo.asset_mcp_save_called";
    public const string ProjectDemoAssetDownloaded = "project_demo.asset_downloaded";
    public const string ProjectYouTubeChanged = "project_youtube.changed";
    public const string BackupSettingsSaved = "backup.settings_saved";
    public const string BackupConnectionTested = "backup.connection_tested";
    public const string BackupRunStarted = "backup.run_started";

    public const string MeetingAdded = "meeting.added";
    public const string MeetingViewed = "meeting.viewed";
    public const string MeetingUpdated = "meeting.updated";
    public const string MeetingsListed = "meetings.listed";
    public const string MeetingTranscriptEdited = "meeting.transcript_edited";
    public const string MeetingAttendeeResolved = "meeting.attendee_resolved";
    public const string MeetingDuplicateRefused = "meeting.duplicate_refused";
    public const string MeetingSourceSet = "meeting.source_set";
    public const string MeetingsSettingChanged = "meetings.setting_changed";

    public const string DesignSettingChanged = "design.setting_changed";
    public const string AttachmentMockupMarked = "attachment.mockup_marked";
    public const string DesignMockupOpened = "design.mockup_opened";
    public const string DesignMockupsListed = "design.mockups_listed";
    public const string DesignSystemRead = "design.system_read";
    public const string DesignCheckStoryAdded = "design.check_story_added";
    public const string DesignSystemFetched = "design.system_fetched";

    public const string DesignReviewSettingChanged = "design_review.setting_changed";
    public const string AttachmentDesignMarked = "attachment.design_marked";
    public const string DesignReviewOpened = "design_review.opened";
    public const string DesignReviewAnswerConfirmed = "design_review.answer_confirmed";
    public const string DesignReviewCommentAdded = "design_review.comment_added";
    public const string DesignReviewCommentReopened = "design_review.comment_reopened";
    public const string DesignReviewBatchSent = "design_review.batch_sent";
    public const string DesignReviewVersionReturned = "design_review.version_returned";
    public const string DesignReviewSessionEnded = "design_review.session_ended";
    public const string DesignReviewRead = "design_review.read";
    public const string DesignReviewReplied = "design_review.replied";

    // Rituals. ritual.run_started comes from the run starter for every run, scheduled or by Run now; a finished run needs no
    // event of its own because agent_session.finished covers it.
    public const string RitualSaved = "ritual.saved";
    public const string RitualSwitched = "ritual.switched";
    public const string RitualRunStarted = "ritual.run_started";
    public const string RitualRunOpened = "ritual.run_opened";
    public const string RitualRunAnswered = "ritual.run_answered";
    public const string RitualRunStopped = "ritual.run_stopped";
    public const string RitualsSettingChanged = "rituals.setting_changed";

    // The project's Findings switch was turned on or off (property enabled).
    public const string FindingsSettingChanged = "findings.setting_changed";

    // The tools findings_guide and findings_report.
    public const string FindingsGuideRead = "findings.guide_read";
    public const string FindingsReportRead = "findings.report_read";

    // The project's sprints switch was turned on or off (property enabled).
    public const string SprintsSettingChanged = "sprints.setting_changed";

    // The UI source folders in a project's General settings were changed (property count: how many folders it now has).
    public const string UiSourceFoldersSettingChanged = "project.ui_source_folders_changed";

    // update_progress closed a Story and looked for tasks without an approved review (property count: how many there were, 0 included).
    public const string StoryReviewChecked = "story.review_checked";

    // The unit a project estimates in was changed in its settings (property to: points or tokens).
    public const string EstimateUnitSettingChanged = "estimate_unit.setting_changed";

    // The tool create_ritual, preview and apply. An applied create also self-emits ritual.saved with surface mcp.
    public const string RitualMcpCreateCalled = "ritual.mcp_create_called";

    // System: the backup job emits it when a run ends, whatever started it.
    public const string BackupRunFinished = "backup.run_finished";

    // Once per automation run that finished or could not start, with automation_outcome and chain_depth.
    public const string AutomationFinished = "automation.finished";

    public static readonly IReadOnlySet<string> All = typeof(UsageEventNames)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.IsLiteral)
        .Select(f => (string)f.GetRawConstantValue()!)
        .ToHashSet(StringComparer.Ordinal);
}
