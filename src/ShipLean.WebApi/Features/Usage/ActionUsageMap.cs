using ShipLean.Contracts.Usage;

namespace ShipLean.WebApi.Features.Usage;

// Every controller action, keyed "Controller.Action" (strings, so Usage does not reference other features), mapped to the event
// the filter emits, to SelfEmitted, or to Untracked with a reason. ActionUsageMapTests fails the build when an action is missing.
public static class ActionUsageMap
{
    private const string ScreenCounts = "A read: the screen view already counts it.";
    private const string Helper = "A helper call made while editing; it changes and opens nothing.";
    private const string Noise = "Noise: protocol or bulk traffic that other events already count.";

    public static readonly IReadOnlyDictionary<string, ActionUsage> All = Build();

    private static Dictionary<string, ActionUsage> Build()
    {
        Dictionary<string, ActionUsage> map = new(StringComparer.Ordinal);

        void Add(ActionUsage usage, params string[] actions)
        {
            foreach (var action in actions)
            {
                map.Add(action, usage);
            }
        }

        Add(ActionUsage.Track(UsageEventNames.AuthSignedOut), "Auth.Logout");
        Add(ActionUsage.Track(UsageEventNames.AuthPasswordChanged), "Auth.ChangePassword");
        Add(ActionUsage.Track(UsageEventNames.AuthOtherSessionsSignedOut), "Auth.SignOutOthers");
        Add(ActionUsage.Track(UsageEventNames.AgentRevoked), "ConnectedAgents.Revoke");
        Add(ActionUsage.Track(UsageEventNames.AgentSessionStarted), "AgentSession.Start");
        Add(ActionUsage.Track(UsageEventNames.AgentSessionStopped), "AgentSession.Stop");
        Add(ActionUsage.Track(UsageEventNames.ProjectLeft), "ProjectSettings.Leave");
        Add(ActionUsage.Track(UsageEventNames.ProjectSettingsChanged), "ProjectSettings.Put");
        Add(ActionUsage.Track(UsageEventNames.ProjectForecastChanged), "Forecast.PutOverride");
        Add(ActionUsage.Track(UsageEventNames.WorkItemCreated), "WorkItems.Create");
        Add(ActionUsage.Track(UsageEventNames.WorkItemViewed), "ProjectWorkItems.ByKey");
        Add(ActionUsage.Track(UsageEventNames.WorkItemUpdated), "WorkItems.Patch");
        Add(ActionUsage.Track(UsageEventNames.WorkItemStatusConfirmed), "WorkItemStatus.Confirm");
        Add(ActionUsage.Track(UsageEventNames.WorkItemMoved, board: "board"), "BoardView.Move");
        Add(ActionUsage.Track(UsageEventNames.WorkItemMoved, board: "feature_board"), "FeatureBoard.Move");
        Add(ActionUsage.Track(UsageEventNames.WorkItemMoved, board: "no_feature_board"), "NoFeatureBoard.Move");
        Add(ActionUsage.Track(UsageEventNames.WorkItemMoved, board: "taskboard"), "Taskboard.Move");
        Add(ActionUsage.Track(UsageEventNames.WorkItemReordered), "WorkItems.Reorder");
        Add(ActionUsage.Track(UsageEventNames.WorkItemRemoved), "WorkItems.Remove");
        Add(ActionUsage.Track(UsageEventNames.BacklogBulkWritten), "BacklogWrites.Bulk");
        Add(ActionUsage.Track(UsageEventNames.BacklogItemsAdded), "BacklogWrites.Add");
        Add(ActionUsage.Track(UsageEventNames.SearchPerformed), "Search.Get");
        Add(ActionUsage.Track(UsageEventNames.CommentAdded), "WorkItemComments.Add");
        Add(ActionUsage.Track(UsageEventNames.CommentEdited), "Comments.Edit");
        Add(ActionUsage.Track(UsageEventNames.CommentSuperseded), "Comments.Supersede");
        Add(ActionUsage.Track(UsageEventNames.CommentArchived), "Comments.Archive");
        Add(ActionUsage.Track(UsageEventNames.AttachmentAdded), "WorkItemAttachments.Upload");
        Add(ActionUsage.Track(UsageEventNames.AttachmentViewed), "AttachmentMarkdown.View");
        Add(ActionUsage.SelfEmitted, "Attachments.Download");
        Add(ActionUsage.Track(UsageEventNames.AttachmentViewed), "AttachmentVideo.View");
        Add(ActionUsage.Track(UsageEventNames.AttachmentViewed), "AttachmentFrame.Open");
        Add(ActionUsage.Track(UsageEventNames.AttachmentVideoPlayed), "AttachmentVideo.Play");
        Add(ActionUsage.Track(UsageEventNames.AttachmentArchived), "Attachments.Archive");
        Add(ActionUsage.Track(UsageEventNames.AttachmentMockupMarked), "Attachments.ScreenMockup");
        Add(ActionUsage.Track(UsageEventNames.DesignMockupOpened), "MockupFrame.Open");
        Add(ActionUsage.SelfEmitted, "DesignFrame.Open");
        Add(ActionUsage.Track(UsageEventNames.DesignSystemRead), "DesignSystem.Read");
        Add(ActionUsage.Untracked(ScreenCounts), "DesignReviews.Get");
        Add(ActionUsage.SelfEmitted, "DesignAnswers.Confirm", "DesignUpload.Upload");
        Add(ActionUsage.Track(UsageEventNames.DesignReviewCommentAdded), "DesignComments.Add");
        Add(ActionUsage.Track(UsageEventNames.DesignReviewCommentReopened), "DesignComments.Reopen");
        Add(ActionUsage.Untracked("A reply is part of a comment thread; the comment and the batch it is sent in are what the review counts."), "DesignComments.Reply");
        Add(ActionUsage.Untracked("Resolving a comment is not a measure of the review; reopening one is counted."), "DesignComments.Resolve");
        Add(ActionUsage.Track(UsageEventNames.DesignReviewBatchSent), "DesignBatches.Send");
        Add(ActionUsage.Track(UsageEventNames.DesignReviewSessionEnded), "DesignBatches.End");
        Add(ActionUsage.Track(UsageEventNames.AttachmentDesignMarked), "DesignMark.Set");
        Add(ActionUsage.Track(UsageEventNames.DesignCheckStoryAdded), "DesignSystem.AddStory");
        Add(ActionUsage.Track(UsageEventNames.LinkAdded), "WorkItemLinks.Add");
        Add(ActionUsage.Track(UsageEventNames.LinkCardAdded), "LinkCards.Add");
        Add(ActionUsage.Track(UsageEventNames.LinkCardEdited), "LinkCards.Edit");
        Add(ActionUsage.Track(UsageEventNames.LinkCardArchived), "LinkCards.Archive");
        Add(ActionUsage.Track(UsageEventNames.LinkCardRefreshed), "LinkCardsRefresh.Refresh");
        Add(ActionUsage.Track(UsageEventNames.TaskChangesViewed), "TaskChanges.Page");
        Add(ActionUsage.Track(UsageEventNames.MeetingAdded), "Meetings.Add");
        Add(ActionUsage.Track(UsageEventNames.MeetingUpdated), "Meetings.Update");
        Add(ActionUsage.Untracked(ScreenCounts), "Meetings.List", "Meetings.Get");
        Add(ActionUsage.Untracked(ScreenCounts), "DesignMockups.List", "DesignMockups.Feature", "DesignSystem.Get");
        Add(ActionUsage.Track(UsageEventNames.TaskCommitsAdded), "TaskChanges.AddCommit");
        Add(ActionUsage.Track(UsageEventNames.CodeCommentAdded), "TaskChanges.AddComment");
        Add(ActionUsage.Track(UsageEventNames.CodeCommentReplied), "TaskChanges.ReplyToComment");
        Add(ActionUsage.Track(UsageEventNames.CodeCommentResolved), "TaskChanges.ResolveComment");
        Add(ActionUsage.Track(UsageEventNames.TaskChangesApproved), "TaskChanges.Approve");
        Add(ActionUsage.Track(UsageEventNames.TaskChangesRequested), "TaskChanges.RequestChanges");
        Add(ActionUsage.Track(UsageEventNames.SprintCreated), "ProjectSprints.Create");
        Add(ActionUsage.Track(UsageEventNames.SprintUpdated), "Sprints.Update");
        Add(ActionUsage.Track(UsageEventNames.SprintDeleted), "Sprints.Delete");
        Add(ActionUsage.Track(UsageEventNames.SprintCapacityChanged), "SprintCapacity.Put");
        Add(ActionUsage.Track(UsageEventNames.SprintRolledOver), "SprintRollover.Apply");
        Add(ActionUsage.Track(UsageEventNames.BoardSettingsChanged), "BoardSettings.Put");
        Add(ActionUsage.Track(UsageEventNames.RetroPointAdded), "RetroPoints.Add");
        Add(ActionUsage.Track(UsageEventNames.RetroSearched), "RetroSearch.Search");
        Add(ActionUsage.Track(UsageEventNames.RetroPointArchived), "RetroPoints.Archive");
        Add(ActionUsage.Track(UsageEventNames.RetroPointMoved), "RetroPoints.MoveTheme");
        Add(ActionUsage.Track(UsageEventNames.RetroActionCreated), "RetroActions.Create");
        Add(ActionUsage.Track(UsageEventNames.RetroActionPointsAdded), "RetroActions.AddPoints");
        Add(ActionUsage.Track(UsageEventNames.RetroActionUpdated), "RetroActions.Update");
        Add(ActionUsage.Track(UsageEventNames.RetroThemesMerged), "RetroThemeWrites.Merge", "RetroMergeProposals.Merge");
        Add(ActionUsage.Track(UsageEventNames.RetroMergeKeptApart), "RetroMergeProposals.KeepApart");
        Add(ActionUsage.Track(UsageEventNames.RetroThemeRenamed), "RetroThemeWrites.Rename");
        Add(ActionUsage.Track(UsageEventNames.RetroPointNotNeeded), "RetroDecisions.NotNeeded");
        Add(ActionUsage.Track(UsageEventNames.RetroNotNeededUndone), "RetroDecisions.UndoNotNeeded");
        Add(ActionUsage.Track(UsageEventNames.ImportStarted), "ImportJobs.Start");
        Add(ActionUsage.Track(UsageEventNames.ImportJobChanged), "ImportJobs.Rerun", "ImportJobs.Retry", "ImportJobs.Skip", "ImportJobs.Stop");
        Add(ActionUsage.Track(UsageEventNames.ImportJiraConnected), "Jira.Put");
        Add(ActionUsage.Track(UsageEventNames.ProfileUpdated), "Profile.Update");
        Add(ActionUsage.Track(UsageEventNames.ProfilePhotoChanged), "Profile.ReplacePhoto", "Profile.RemovePhoto");
        Add(ActionUsage.SelfEmitted, "Profile.SetTimeZone");
        Add(ActionUsage.Untracked("A read: the Profile page's screen view already counts it."), "Profile.TimeZones");
        Add(ActionUsage.Track(UsageEventNames.SprintDemoCreated), "SprintDemo.Create");
        Add(ActionUsage.Track(UsageEventNames.SprintDemoYouTubeRetried), "SprintDemo.RetryYouTube");
        Add(ActionUsage.Track(UsageEventNames.FeatureDemoCreated), "FeatureDemo.Create");
        Add(ActionUsage.Track(UsageEventNames.FeatureDemoYouTubeRetried), "FeatureDemo.RetryYouTube");
        Add(ActionUsage.Untracked("A read: the Demo page's screen view counts it."), "FeatureDemo.Get");
        Add(ActionUsage.Track(UsageEventNames.ItemVideoYouTubeRetried), "AttachmentYouTube.Retry");
        Add(ActionUsage.Track(UsageEventNames.ProjectDemoSettingsChanged), "ProjectDemoSettings.Put");
        Add(ActionUsage.Track(UsageEventNames.IssueIntakeSettingsChanged), "IssueIntakeSettings.Put");
        Add(ActionUsage.Track(UsageEventNames.ProjectDemoBrandChanged), "DemoBrand.ReplaceLogo", "DemoBrand.RemoveLogo", "DemoBrand.PutTokens");
        Add(ActionUsage.Track(UsageEventNames.ProjectDemoAssetChanged), "DemoAssets.Add", "DemoAssets.Edit", "DemoAssets.Remove", "DemoAssets.Restore");
        Add(ActionUsage.Track(UsageEventNames.ProjectYouTubeChanged), "YouTube.Check", "YouTube.Disconnect");
        Add(ActionUsage.Track(UsageEventNames.InstanceSettingsChanged), "Instance.PutSettings");
        Add(ActionUsage.Track(UsageEventNames.InstanceIntegrationsChanged), "Integrations.Put");
        Add(ActionUsage.Track(UsageEventNames.InstanceAnalyticsChanged), "Analytics.Put");
        Add(ActionUsage.Track(UsageEventNames.InstanceAgentConnectionCreated), "AgentConnections.Create");
        Add(
            ActionUsage.Track(UsageEventNames.InstanceAgentConnectionChanged),
            "AgentConnections.Update",
            "AgentConnections.Archive",
            "AgentConnections.RegenerateSecret",
            "AgentConnections.RegenerateToken");
        Add(ActionUsage.Track(UsageEventNames.InstanceAgentConnectionTested), "AgentConnections.Test");
        Add(ActionUsage.Track(UsageEventNames.InstanceAgentRunOpened), "AgentRuns.Get");
        // Anonymous caller: UsageActionFilter records nothing without an actor, so the upload fires the event itself after it succeeds (E1, SHIP-1652).
        Add(ActionUsage.SelfEmitted, "AgentLogUpload.Upload");
        Add(ActionUsage.Untracked("A settings read."), "AgentConnections.Health", "CursorModels.List");
        Add(ActionUsage.Track(UsageEventNames.InstanceUserAdded), "UsersAdmin.Add");
        Add(
            ActionUsage.Track(UsageEventNames.InstanceUserChanged),
            "UsersAdmin.ChangeEmail",
            "UsersAdmin.IssueOneTimePassword",
            "UsersAdmin.SetDisabled",
            "UsersAdmin.SetInstanceAdmin",
            "UsersAdmin.Unlock");
        Add(ActionUsage.Track(UsageEventNames.InstanceSearchReindexed), "SearchAdmin.Reindex");
        Add(ActionUsage.Track(UsageEventNames.RitualSaved), "Rituals.Create", "Rituals.Update");
        Add(ActionUsage.Track(UsageEventNames.RitualSwitched), "Rituals.SetEnabled");
        Add(ActionUsage.Track(UsageEventNames.RitualRunOpened), "RitualRuns.Seen");
        Add(ActionUsage.Track(UsageEventNames.RitualRunAnswered), "RitualRuns.Reply");
        Add(ActionUsage.Track(UsageEventNames.RitualRunStopped), "RitualRuns.Stop");
        Add(ActionUsage.SelfEmitted, "Rituals.RunNow");
        Add(ActionUsage.Track(UsageEventNames.BackupSettingsSaved), "Backups.Put");
        Add(ActionUsage.Track(UsageEventNames.BackupConnectionTested), "Backups.Test");
        Add(ActionUsage.Track(UsageEventNames.BackupRunStarted), "Backups.Run");

        // Asks: item read (R1)
        Add(ActionUsage.Untracked(ScreenCounts), "WorkItemAsks.Get");

        // Asks: decisions (SV-D2)
        Add(ActionUsage.Track(UsageEventNames.DecisionWithdrawn), "WorkItemDecisions.Withdraw");
        Add(ActionUsage.Track(UsageEventNames.DecisionDiscussed), "WorkItemDecisions.Discuss");
        Add(ActionUsage.SelfEmitted, "WorkItemDecisions.Confirm", "WorkItemDecisions.Change");

        // Asks: questions (SV-Q)
        Add(ActionUsage.Track(UsageEventNames.QuestionAnswered), "WorkItemQuestions.Answer");
        Add(ActionUsage.Track(UsageEventNames.QuestionWithdrawn), "WorkItemQuestions.Withdraw");

        // Asks: history and waiting (SV-W)
        Add(ActionUsage.Untracked(ScreenCounts), "Waiting.Get");

        // Inbox (SHIP-926)
        Add(ActionUsage.Untracked(ScreenCounts), "Inbox.Get", "Inbox.Answered");
        Add(ActionUsage.Track(UsageEventNames.MentionSeen), "Mentions.Seen");
        Add(ActionUsage.Track(UsageEventNames.MentionReplied), "Mentions.Reply");

        // Phone screens (SHIP-916)
        Add(ActionUsage.Untracked("A read: the phone's Features screen view already counts it."), "FeaturesOverview.Get", "FeatureDigest.Get");
        Add(ActionUsage.Track(UsageEventNames.FeatureDigestSeen), "FeatureDigest.MarkSeen");
        Add(ActionUsage.Track(UsageEventNames.RetroPointSupported), "RetroSupport.Support");
        Add(ActionUsage.Track(UsageEventNames.RetroPointUnsupported), "RetroSupport.Withdraw");

        Add(ActionUsage.Untracked("Web vitals readings go to the analytics provider on their own pipeline, not as usage events."), "WebVitals.Post");
        Add(ActionUsage.Untracked("A settings read the SPA makes once per page load to decide whether to measure web vitals."), "WebVitals.Config");

        // Self-emitted: the action knows what the filter cannot (which sign-in, which decision, the new project, the screen, the sort).
        Add(ActionUsage.SelfEmitted, "Auth.Login", "Consent.Decide", "ProjectCreation.Create", "Instance.Join", "Usage.Screen",
            "ProjectUsage.BacklogSort", "ProjectUsage.TimelineOpened", "ProjectUsage.TimelineBarSelected", "ProjectUsage.BoardFilterOpened", "ProjectUsage.BoardHealthFiltered", "ProjectUsage.BoardTagFiltered", "ProjectUsage.BoardTagsDisplayed",
            "ProjectUsage.InspectionMetricsViewed", "ProjectUsage.InspectionMetricsPeriodOpened", "ProjectUsage.InspectionMetricsTaskOpened", "ProjectUsage.RetroThemeSheetOpened",
            "ProjectUsage.PromptsOpened", "ProjectUsage.PromptCustomizeOpened", "ProjectUsage.PromptsSearchPicked",
            "ProjectUsage.DescriptionTicketOpened", "ProjectUsage.BoardOpenedFromItem");

        // Inspection (SHIP-1463): reads are counted by the section's own events (sent through the usage POST), which is self-emitted.
        Add(ActionUsage.Untracked(ScreenCounts), "InspectionRuns.Section", "InspectionRuns.Run", "InspectionRuns.Row", "InspectionSettings.Get");
        Add(ActionUsage.Untracked("An admin's own configuration change; the project's settings are not an analytics subject."), "InspectionSettings.Put");
        Add(ActionUsage.Untracked(Helper), "InspectionAgentSetup.Get");
        Add(ActionUsage.Untracked("An operator's health check; no project."), "InspectionHealth.Get");
        Add(ActionUsage.SelfEmitted, "InspectionUsage.Report");

        // Prompts (SHIP-744): the tab's own report counts the screen; each write names its event, and the prompt is added in the action.
        Add(ActionUsage.Untracked("A read: prompts.opened counts the tab."), "ProjectPrompts.Page", "ProjectPrompts.History", "ProjectPrompts.Assembled");
        Add(ActionUsage.Untracked("A read for the menu's dot, made on every page; no one opens it."), "ProjectPrompts.Mark");
        Add(ActionUsage.SelfEmitted, "ProjectPrompts.SaveVersion");
        Add(ActionUsage.Track(UsageEventNames.PromptBuiltInUsed), "ProjectPrompts.UseBuiltIn");
        Add(ActionUsage.Track(UsageEventNames.PromptVersionRestored), "ProjectPrompts.UseVersion");
        Add(ActionUsage.Track(UsageEventNames.PromptUpdateKept), "ProjectPrompts.KeepMine");

        // Device sessions: the exchange is the sign-in event; revoke and current carry the reason they ended.
        Add(ActionUsage.Untracked("Issues a code; the exchange is the event."), "DeviceSignIn.Codes");
        Add(ActionUsage.SelfEmitted, "DeviceSignIn.Exchange", "DeviceSessions.Revoke", "DeviceSessions.Current");
        Add(ActionUsage.Untracked(ScreenCounts), "DeviceSessions.List");

        Add(
            ActionUsage.Untracked(Helper),
            "Markdown.Render",
            "AttachmentCheck.Check",
            "ImportMapping.Suggest",
            "LinkCards.Preview",
            "Jira.Test",
            "ProjectCreation.KeyCheck",
            "FeatureSlug.Check",
            "BacklogWrites.Duplicates",
            "Analytics.Test",
            "Backups.CronPreview",
            "Rituals.SchedulePreview");
        Add(
            ActionUsage.Untracked(Noise),
            "Preferences.Get",
            "Preferences.Put",
            "Preferences.ResetViews",
            "OAuthToken.Token",
            "OAuthRevoke.Revoke",
            "OAuthAuthorize.Authorize",
            "ClientRegistration.Register",
            "AuthorizationServerMetadata.Get",
            "Uploads.Upload",
            "Downloads.Download",
            "MockupFiles.Serve",
            "DesignFrameFiles.Serve",
            "LinkCardImages.Favicon",
            "LinkCardImages.Image");
        Add(ActionUsage.Untracked("Anonymous, one-time upload token: the delivery that follows publishes SprintDemoChanged or FeatureDemoChanged and is counted by sprint_demo.delivered or feature_demo.delivered, and the demo's creation is counted by SprintDemo.Create or FeatureDemo.Create."), "DemoUpload.Upload");
        Add(ActionUsage.Untracked("Anonymous, one-time upload token: the link's issue is counted by publish_video, and the send that follows by the publisher's item_video.youtube_sent."), "ItemVideoUpload.Upload");
        Add(ActionUsage.Untracked("Anonymous, one-time upload token: the thumbnail link's issue is counted by publish_video, and whether YouTube took it by the thumbnail property of item_video.youtube_sent."), "ItemVideoUpload.UploadThumbnail");
        Add(ActionUsage.Untracked("Anonymous, one-time upload token: the upload URL's issue is counted by create_payload_upload, and the call that uses the payload by its own tool."), "PayloadUploads.Upload");
        Add(ActionUsage.Untracked("Only builds Google's consent address; nothing changes until the callback and the check, and the check is counted by YouTube.Check."), "YouTube.Start");
        Add(ActionUsage.Untracked("Anonymous browser redirect from Google with no session of its own; the connection it stores is counted by YouTube.Check when the person confirms it."), "YouTube.Callback");
        Add(ActionUsage.Untracked("Anonymous, token-authenticated download of the project's logo for the agent making a demo; the demo's creation is counted by SprintDemo.Create."), "DemoLogoDownload.Download");
        Add(ActionUsage.Untracked("Anonymous, token-authenticated download of a demo asset's file: the download counts itself as project_demo.asset_downloaded, once, only without a Range header."), "DemoAssetDownload.Download");
        Add(ActionUsage.Untracked("Anonymous, one-time upload token: the link's issue is counted by the save tool's own event, project_demo.asset_mcp_save_called."), "DemoAssetUpload.Upload");
        Add(ActionUsage.Untracked("Anonymous reports from other apps' libraries: they are the Findings data itself, not someone using ShipLean."), "FindingsCollector.Post");
        Add(ActionUsage.Untracked("Anonymous, signature-authenticated webhook: counted as a system event where it is handled."), "Webhooks.GitHub", "Webhooks.GitLab");
        Add(ActionUsage.Untracked("The item detail view loads the item by key (ProjectWorkItems.ByKey), which is the one that counts; tracking both would count a view twice."), "WorkItems.Get");
        Add(
            ActionUsage.Untracked(ScreenCounts),
            "AgentConnections.List",
            "AgentRuns.List",
            "AgentSession.Availability",
            "AgentSession.Sessions",
            "Analytics.Get",
            "Backups.Get",
            "Rituals.List",
            "Rituals.Mark",
            "Rituals.Form",
            "Rituals.Get",
            "RitualRuns.List",
            "RitualRuns.Get",
            "Auth.Instance",
            "GoogleSignIn.Start",
            "BoardSettings.Get",
            "BoardView.Get",
            "DemoBrand.Logo",
            "ConnectedAgents.List",
            "Consent.Get",
            "FeatureBoardRead.Get",
            "NoFeatureBoardRead.Get",
            "TaskBoards.Get",
            "FeatureTimeline.Get",
            "Findings.Get",
            "Holidays.Countries",
            "ImportJobs.Errors",
            "ImportJobs.Get",
            "ImportJobs.List",
            "ImportJobs.ListForProject",
            "ImportJobs.Log",
            "InspectionMetrics.Get",
            "Instance.GetSettings",
            "IssueIntakeSettings.Get",
            "Instance.ListProjects",
            "Integrations.Get",
            "Jira.Get",
            "Jira.Projects",
            "LevelBacklog.Get",
            "LinkCards.List",
            "McpUrl.Get",
            "Me.Get",
            "ProjectBoards.List",
            "ProjectCreation.FirstSprint",
            "ProjectForecast.Get",
            "ProjectDemoSettings.Get",
            "DemoAssets.Content",
            "Projects.ByKey",
            "Projects.Get",
            "Projects.List",
            "Projects.Members",
            "Projects.Sprints",
            "Projects.States",
            "EstimateSwitch.Get",
            "ProjectSettings.Get",
            "ProjectSettings.SprintsToClose",
            "ProjectSprints.Next",
            "ProjectVelocity.Get",
            "ProjectWorkItems.List",
            "ProjectWorkItems.Tags",
            "RetroActionDialog.Get",
            "RetroActions.Get",
            "RetroFeatures.List",
            "RetroInsights.Get",
            "RetroItems.Get",
            "RetroThemes.List",
            "SprintCapacity.Get",
            "SprintDemo.Get",
            "SprintMetrics.Get",
            "SprintRetro.Get",
            "SprintRollover.Get",
            "StoriesBacklog.Get",
            "TaskChanges.Section",
            "Taskboard.Get",
            "UserPhoto.Get",
            "Users.ByEmail",
            "UsersAdmin.List",
            "WorkItemAttachments.List",
            "WorkItemChildren.List",
            "WorkItemComments.List",
            "WorkItemHistory.Get",
            "WorkItemRetros.Get");

        return map;
    }
}
