using System.Text.Json.Serialization;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.WorkItems;
using ShipLean.WebApi.Features.Mcp.Tools.Code;
using ShipLean.WebApi.Features.Mcp.Tools.Feature;

namespace ShipLean.WebApi.Features.Mcp.Tools.Orient;

// Goal, Status, Verified, Slug, Started, SharedBranch and Measure are a Feature's and are left out of the JSON for any other type (Started is the day, as the app labels it).
// commits and open_code_comments are a Task's or Bug's; both are empty for any other type.
// found_before_release is a Bug's (SHIP-1398 QK2) and is left out of the JSON for any other type.
// meetings are the meetings linked to the item (title, date, summary; never a transcript): an empty list when none, and left out of
// the JSON for a meeting itself or when the project has Meetings off.
// parents are nearest first. comments and history are newest first: the last 5 comments and the last 10 revisions.
// comments_older is the `at` of the oldest comment in this page when older comments exist; pass it as comments_before for the next page.
public sealed record WorkItemResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("assignee")] string? Assignee,
    [property: JsonPropertyName("sprint")] string? Sprint,
    [property: JsonPropertyName("priority")] int Priority,
    [property: JsonPropertyName("points")] decimal? Points,
    [property: JsonPropertyName("severity")] int? Severity,
    [property: JsonPropertyName("tags")] IReadOnlyList<string> Tags,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("acceptance_criteria")] IReadOnlyList<WorkItemResult.Criterion> AcceptanceCriteria,
    [property: JsonPropertyName("repro_steps")] string ReproSteps,
    [property: JsonPropertyName("revision")] int Revision,
    [property: JsonPropertyName("parents")] IReadOnlyList<WorkItemResult.Ref> Parents,
    [property: JsonPropertyName("children")] IReadOnlyList<WorkItemResult.Child> Children,
    [property: JsonPropertyName("links")] IReadOnlyList<WorkItemResult.Link> Links,
    [property: JsonPropertyName("comments")] IReadOnlyList<WorkItemResult.Comment> Comments,
    [property: JsonPropertyName("comments_older")] string? CommentsOlder,
    [property: JsonPropertyName("attachments")] IReadOnlyList<WorkItemResult.Attachment> Attachments,
    [property: JsonPropertyName("history")] IReadOnlyList<WorkItemResult.HistoryEntry> History,
    [property: JsonPropertyName("decisions")] IReadOnlyList<WorkItemResult.DecisionView> Decisions,
    [property: JsonPropertyName("questions")] IReadOnlyList<WorkItemResult.QuestionView> Questions,
    [property: JsonPropertyName("open_questions")] int OpenQuestions,
    [property: JsonPropertyName("open_decisions")] int OpenDecisions,
    [property: JsonPropertyName("agent_sessions")] IReadOnlyList<WorkItemResult.AgentSessionLine> AgentSessions,
    [property: JsonPropertyName("commits")] IReadOnlyList<ItemCommit> Commits,
    [property: JsonPropertyName("open_code_comments")] IReadOnlyList<OpenCodeComment> OpenCodeComments,
    [property: JsonPropertyName("goal")] string? Goal = null,
    [property: JsonPropertyName("status")] string? Status = null,
    [property: JsonPropertyName("verified")] VerifiedLine? Verified = null,
    [property: JsonPropertyName("slug")] string? Slug = null,
    [property: JsonPropertyName("started")] string? Started = null,
    [property: JsonPropertyName("found_before_release")] bool? FoundBeforeRelease = null,
    [property: JsonPropertyName("meetings")] IReadOnlyList<MeetingLine>? Meetings = null,
    [property: JsonPropertyName("queued_commits")] IReadOnlyList<QueuedCommitLine>? QueuedCommits = null,
    [property: JsonPropertyName("state_lock"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] WorkItemResult.StateLockView? StateLock = null,
    [property: JsonPropertyName("estimate")] McpEstimate? Estimate = null,
    [property: JsonPropertyName("shared_branch")] string? SharedBranch = null,
    [property: JsonPropertyName("measure")] WorkItemResult.MeasureView? Measure = null) : McpResult(Project, OpenUrl)
{
    public sealed record Criterion(
        [property: JsonPropertyName("text")] string Text,
        [property: JsonPropertyName("done")] bool Done);

    public sealed record Ref(
        [property: JsonPropertyName("key")] string Key,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("title")] string Title);

    public sealed record Child(
        [property: JsonPropertyName("key")] string Key,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("state")] string State,
        [property: JsonPropertyName("assignee")] string? Assignee,
        [property: JsonPropertyName("estimate")] McpEstimate? Estimate);

    public sealed record Link(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("key")] string? Key,
        [property: JsonPropertyName("title")] string? Title,
        [property: JsonPropertyName("url")] string? Url);

    public sealed record Comment(
        [property: JsonPropertyName("author")] string? Author,
        [property: JsonPropertyName("agent_name")] string? AgentName,
        [property: JsonPropertyName("at")] string At,
        [property: JsonPropertyName("at_label")] string AtLabel,
        [property: JsonPropertyName("body")] string Body);

    public sealed record Attachment(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("size_bytes")] long SizeBytes,
        [property: JsonPropertyName("content_type")] string ContentType,
        [property: JsonPropertyName("is_markdown")] bool IsMarkdown,
        [property: JsonPropertyName("uploaded_by")] string? UploadedBy,
        [property: JsonPropertyName("at")] string At,
        [property: JsonPropertyName("agent_name")] string? AgentName,
        [property: JsonPropertyName("via")] string? Via,
        [property: JsonPropertyName("youtube")] AttachmentYouTube? YouTube = null,
        [property: JsonPropertyName("screen_mockup")] bool ScreenMockup = false);

    // A video sent with publish_video: state is pending, published, failed or deleted; url and privacy once published, failure when it failed, and warning when
    // it published but its thumbnail or playlist didn't stick. deleted says when it was deleted from YouTube and by whom; a deleted video has only that and state.
    public sealed record AttachmentYouTube(
        [property: JsonPropertyName("state")] string State,
        [property: JsonPropertyName("url")] string? Url,
        [property: JsonPropertyName("privacy")] string? Privacy,
        [property: JsonPropertyName("failure")] string? Failure,
        [property: JsonPropertyName("warning")] string? Warning = null,
        [property: JsonPropertyName("deleted")] string? Deleted = null);

    public sealed record HistoryEntry(
        [property: JsonPropertyName("revision")] int Number,
        [property: JsonPropertyName("who")] string? Who,
        [property: JsonPropertyName("agent_name")] string? AgentName,
        [property: JsonPropertyName("at")] string At,
        [property: JsonPropertyName("changes")] IReadOnlyList<Change> Changes);

    public sealed record Change(
        [property: JsonPropertyName("field")] string Field,
        [property: JsonPropertyName("from")] string? From,
        [property: JsonPropertyName("to")] string? To);

    // number is the D-number and label is "D1"; state and answer_kind are lower-case. current_answer is the answer standing now.
    public sealed record DecisionView(
        [property: JsonPropertyName("number")] int Number,
        [property: JsonPropertyName("label")] string Label,
        [property: JsonPropertyName("question")] string Question,
        [property: JsonPropertyName("recommended")] string Recommended,
        [property: JsonPropertyName("alternatives")] IReadOnlyList<string> Alternatives,
        [property: JsonPropertyName("current_answer")] string Answer,
        [property: JsonPropertyName("answer_kind")] string AnswerKind,
        [property: JsonPropertyName("state")] string State,
        [property: JsonPropertyName("raised_by")] string? RaisedBy,
        [property: JsonPropertyName("agent_name")] string? AgentName,
        [property: JsonPropertyName("raised_at")] string RaisedAt,
        [property: JsonPropertyName("answered_by")] string? AnsweredBy,
        [property: JsonPropertyName("answered_agent_name")] string? AnsweredAgentName,
        [property: JsonPropertyName("answered_at")] string? AnsweredAt,
        [property: JsonPropertyName("history_count")] int HistoryCount);

    public sealed record QuestionView(
        [property: JsonPropertyName("number")] int Number,
        [property: JsonPropertyName("label")] string Label,
        [property: JsonPropertyName("text")] string Text,
        [property: JsonPropertyName("options")] IReadOnlyList<string> Options,
        [property: JsonPropertyName("state")] string State,
        [property: JsonPropertyName("asked_by")] string? AskedBy,
        [property: JsonPropertyName("agent_name")] string? AgentName,
        [property: JsonPropertyName("asked_at")] string AskedAt,
        [property: JsonPropertyName("answer")] QuestionAnswer? Answer,
        [property: JsonPropertyName("withdrawn_at")] string? WithdrawnAt);

    // The item's newest agent sessions, newest first. ended is null for a live or stale session; end_text is what the caller's
    // project role may see of how it ended (AgentSessionVisibility); read the rest with get_agent_session.
    public sealed record AgentSessionLine(
        [property: JsonPropertyName("id")] Guid Id,
        [property: JsonPropertyName("connection")] string Connection,
        [property: JsonPropertyName("state")] string State,
        [property: JsonPropertyName("started")] string Started,
        [property: JsonPropertyName("ended")] string? Ended,
        [property: JsonPropertyName("end_reason")] string? EndReason,
        [property: JsonPropertyName("end_text")] string? EndText,
        [property: JsonPropertyName("state_locked")] bool StateLocked,
        [property: JsonPropertyName("automation_result")] AutomationResultLine? AutomationResult);

    // The same names as the measure argument of create_feature and refine_work_item, so what is read can be sent back.
    public sealed record MeasureView(
        [property: JsonPropertyName("what")] string What,
        [property: JsonPropertyName("today")] string Today,
        [property: JsonPropertyName("target")] string Target,
        [property: JsonPropertyName("by")] string By,
        [property: JsonPropertyName("source")] string Source,
        [property: JsonPropertyName("result")] MeasureResultView? Result)
    {
        public static MeasureView? From(FeatureMeasure? measure) => measure is null
            ? null
            : new(measure.What, measure.Today, measure.Target, measure.By, measure.Source, MeasureResultView.From(measure.Result));
    }

    // met is left out while it is not known.
    public sealed record MeasureResultView(
        [property: JsonPropertyName("value")] string Value,
        [property: JsonPropertyName("on")] DateOnly On,
        [property: JsonPropertyName("met")] bool? Met)
    {
        public static MeasureResultView? From(FeatureMeasureResult? result) => result is null ? null : new(result.Value, result.On, result.Met);
    }

    // Who holds the item's state now: since is when the agent's run began, in UTC, and session is null until its session exists.
    public sealed record StateLockView(
        [property: JsonPropertyName("agent")] string Agent,
        [property: JsonPropertyName("phase")] string Phase,
        [property: JsonPropertyName("since")] string Since,
        [property: JsonPropertyName("session"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] Guid? Session);

    // What a finished automation did with the item. ok is false when something needs a person's look.
    public sealed record AutomationResultLine(
        [property: JsonPropertyName("ok")] bool Ok,
        [property: JsonPropertyName("text")] string Text)
    {
        public static AutomationResultLine? From(AutomationResultDto? result) => result is null ? null : new(result.Ok, result.Text);
    }

    public sealed record QuestionAnswer(
        [property: JsonPropertyName("body")] string Body,
        [property: JsonPropertyName("by")] string? By,
        [property: JsonPropertyName("agent_name")] string? AgentName,
        [property: JsonPropertyName("at")] string At);
}
