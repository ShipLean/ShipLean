using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ShipLean.Application.Features.Mcp.Planning.Markers;
using ShipLean.Application.Features.Mcp.Planning.Reads;
using ShipLean.Application.Features.Mcp.Planning.Tree;
using ShipLean.Application.Features.Mcp.Planning.Waves;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Asks;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Comments;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Meetings;
using ShipLean.Contracts.Prompts;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.TaskChanges;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Features.Mcp.Planning;
using ShipLean.WebApi.Features.Mcp.Planning.Briefs;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Orient;

namespace ShipLean.WebApi.Features.Mcp.Tools.Planning;

[McpServerToolType]
internal sealed class BriefTools(ItemResolver items, IPlanReads plans, IAttachmentStore attachments, ICommentStore comments, IAgentAddresses addresses, IItemAsks asks, ITaskCommits taskCommits, ICodeComments codeComments, IPromptResolver prompts, IMeetingLinks meetingLinks, IMeetingsGate meetingsGate)
{
    private const int SummaryLimit = 600;

    [McpServerTool(Name = "get_brief"), McpScope(McpScopes.Read)]
    [Description("The brief to work from for an item of a plan capture_plan created. For a task, the whole brief its agent follows: the common brief, the task's own brief, the shared branch and the report to send back with report_task. For a story, the lead's brief for that lane. For a feature, the conductor's view: its waves in order, each with its stories and whether they are done, and the first wave that can start.")]
    public async Task<CallToolResult> GetBrief(
        [Description("The key of a task, story or feature in a plan, such as SHIP-12.")] string item,
        CancellationToken cancellationToken = default)
    {
        var resolved = await items.ResolveAsync(item, ProjectRole.Member, cancellationToken: cancellationToken);
        var (tree, itemId) = await plans.TreeOfAsync(resolved.Id, cancellationToken);
        var projectKey = PlanningReply.ProjectKeyOf(resolved.Key);
        var issuer = (await addresses.ForCurrentRequestAsync(cancellationToken)).Issuer;
        var openUrl = McpOpenUrls.WorkItem(issuer, projectKey, resolved.Key);

        var prefix = await BriefPlanContext.PrefixAsync(attachments, comments, tree, StoryId(tree, itemId), cancellationToken);
        var asksMarkdown = await AsksAsync(tree, itemId, cancellationToken);
        BriefResult result;
        if (itemId == tree.Feature.Id)
        {
            result = FeatureBrief(tree, projectKey, openUrl, prefix, asksMarkdown);
        }
        else if (tree.Stories.FirstOrDefault(story => story.Id == itemId) is { } story)
        {
            var lead = await prompts.ResolveAsync(new PromptRequest(resolved.ProjectId, PromptKey.Lead, ItemKey: story.Key), cancellationToken);
            result = new BriefResult(projectKey, openUrl, resolved.Key, "story", Prefix(prefix, WithAsks(asksMarkdown, lead.WithFiles(BriefMarkdown.ForStory(tree, story, lead.Text)))), null, null, [], []);
        }
        else
        {
            result = await TaskBriefAsync(tree, itemId, resolved.ProjectId, projectKey, openUrl, resolved.Key, prefix, asksMarkdown, cancellationToken);
        }
        result = await WithMeetingsAsync(result, tree, itemId, resolved.ProjectId, cancellationToken);
        return PlanningReply.Of(result, $"The brief for {resolved.Key}; the Markdown follows.", result.Markdown);
    }

    // The meetings linked to the item and, below a feature, to its story and the feature, each once. Left out when the project has Meetings off.
    private async Task<BriefResult> WithMeetingsAsync(BriefResult result, PlanTree tree, Guid itemId, Guid projectId, CancellationToken cancellationToken)
    {
        if (!await meetingsGate.IsEnabledAsync(projectId, cancellationToken))
        {
            return result;
        }
        // A story and a feature list their own meetings; a task also rolls up those of its story and feature.
        var ids = new List<Guid> { itemId };
        if (itemId != tree.Feature.Id && StoryId(tree, itemId) is { } storyId && storyId != itemId)
        {
            ids.Add(storyId);
            ids.Add(tree.Feature.Id);
        }
        var linked = new List<MeetingLine>();
        foreach (var id in ids)
        {
            linked.AddRange((await meetingLinks.LinkedToAsync(id, cancellationToken)).Where(m => linked.All(known => known.Key != m.Key)).Select(m => MeetingLine.From(m, SummaryLimit)));
        }
        return result with { Markdown = BriefMarkdown.WithMeetings(result.Markdown, linked), Meetings = linked };
    }

    private static Guid? StoryId(PlanTree tree, Guid itemId)
        => tree.Stories.FirstOrDefault(story => story.Id == itemId)?.Id
            ?? tree.Stories.FirstOrDefault(story => story.Tasks.Any(task => task.Id == itemId))?.Id;

    private static string WithAsks(string? asksMarkdown, string body) => asksMarkdown is null ? body : asksMarkdown + "\n\n" + body;

    // The item's own decisions and questions first, then those of its plan parents: task, story, Feature.
    private async Task<string?> AsksAsync(PlanTree tree, Guid itemId, CancellationToken cancellationToken)
    {
        var story = tree.Stories.FirstOrDefault(s => s.Id == itemId) ?? tree.Stories.FirstOrDefault(s => s.Tasks.Any(t => t.Id == itemId));
        var chain = new List<(Guid Id, string Key)>();
        if (itemId != tree.Feature.Id && itemId != story?.Id)
        {
            chain.Add((itemId, story!.Tasks.First(t => t.Id == itemId).Key));
        }
        if (story is not null)
        {
            chain.Add((story.Id, story.Key));
        }
        chain.Add((tree.Feature.Id, tree.Feature.Key));
        var read = new List<(string Key, ItemAsksDto Asks)>();
        foreach (var (id, key) in chain)
        {
            read.Add((key, await asks.GetAsync(id, cancellationToken)));
        }
        return BriefMarkdown.Asks(read);
    }

    private static string Prefix(string rule, string markdown) => rule + "\n\n" + markdown;

    private static BriefResult FeatureBrief(PlanTree tree, string projectKey, string openUrl, string prefix, string? asksMarkdown)
    {
        var waves = PlanWaves.Group(tree);
        var startable = PlanWaves.Startable(tree);
        var view = waves.Select(wave => new BriefWave(
            wave.Wave.Text,
            wave.Done,
            [.. wave.Stories.Select(story => new BriefStory(story.Key, story.Title, story.Lane, story.StateName, PlanWaves.IsDone(story)))])).ToList();
        return new BriefResult(projectKey, openUrl, tree.Feature.Key, "feature", Prefix(prefix, WithAsks(asksMarkdown, BriefMarkdown.ForFeature(tree, waves, startable))), view, startable?.Text, [], []);
    }

    private async Task<BriefResult> TaskBriefAsync(PlanTree tree, Guid taskId, Guid projectId, string projectKey, string openUrl, string key, string prefix, string? asksMarkdown, CancellationToken cancellationToken)
    {
        var task = tree.Stories.SelectMany(story => story.Tasks).First(candidate => candidate.Id == taskId);
        var brief = await prompts.ResolveAsync(new PromptRequest(projectId, PromptKey.Brief, ItemKey: key), cancellationToken);
        var report = await prompts.ResolveAsync(new PromptRequest(projectId, PromptKey.Report, ItemKey: key), cancellationToken);
        // The report's files go in with the report, so they follow it inside the brief; the brief's follow the brief.
        var markdown = brief.WithFiles(BriefMarkdown.ForTask(tree, task, await CommonBriefAsync(tree.Feature.Id, cancellationToken), report.WithFiles(report.Text), brief.Text));
        var (commits, open) = await ItemCodeReads.ReadAsync(taskCommits, codeComments, WorkItemTypeId.Task, taskId, cancellationToken);
        var header = BriefMarkdown.OpenCodeComments(open) is { } section ? WithAsks(asksMarkdown, section) : asksMarkdown;
        return new BriefResult(projectKey, openUrl, key, "task", Prefix(prefix, WithAsks(header, markdown)), null, null, commits, open);
    }

    // The Feature's live common-brief.md, null when it has none.
    private async Task<string?> CommonBriefAsync(Guid featureId, CancellationToken cancellationToken)
    {
        var files = await attachments.ListAsync(featureId, cancellationToken);
        var file = files.FirstOrDefault(candidate => string.Equals(candidate.Name, PlanFiles.CommonBrief, StringComparison.Ordinal));
        if (file is null)
        {
            return null;
        }

        var (_, blob) = await attachments.OpenAsync(file.Id, cancellationToken);
        using var reader = new StreamReader(blob.Content);
        return await reader.ReadToEndAsync(cancellationToken);
    }
}
