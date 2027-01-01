namespace ShipLean.Contracts.Mcp;

// Absolute URLs of the screens a tool links to, from the instance's base URL ("https://planner.example.com"). The
// paths are the patterns in the client's routes.ts and must stay in step with it (a test reads routes.ts).
public static class McpOpenUrls
{
    public static string WorkItem(string baseUrl, string projectKey, string itemKey)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/items/{Segment(itemKey)}");

    public static string WorkItemAttachment(string baseUrl, string projectKey, string itemKey, Guid attachmentId)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/items/{Segment(itemKey)}/attachments/{Segment(attachmentId.ToString())}");

    // level: stories, features or epics.
    public static string Board(string baseUrl, string projectKey, string level)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/boards/{Segment(level)}");

    // level: stories, features or epics. mode: list, planning or tree; null opens the default (list).
    public static string Backlog(string baseUrl, string projectKey, string level, string? mode = null)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/backlogs/{Segment(level)}" + (mode is null ? "" : $"?mode={Segment(mode)}"));

    public static string Sprints(string baseUrl, string projectKey)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/sprints");

    public static string Retros(string baseUrl, string projectKey)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/retros");

    public static string SprintBacklog(string baseUrl, string projectKey, Guid sprintId)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/sprints/{sprintId}/backlog");

    public static string Taskboard(string baseUrl, string projectKey, Guid sprintId)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/sprints/{sprintId}/taskboard");

    // The Task boards list, which stands in for the sprint screens when sprints are off.
    public static string TaskBoards(string baseUrl, string projectKey)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/task-boards");

    // A Feature's demo page.
    public static string FeatureDemo(string baseUrl, string projectKey, string itemKey)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/items/{Segment(itemKey)}/demo");

    // The sprint's demo screen.
    public static string SprintDemo(string baseUrl, string projectKey, Guid sprintId)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/sprints/{sprintId}/demo");

    // The Feature board: the Taskboard scoped to one Feature.
    public static string FeatureBoard(string baseUrl, string projectKey, string itemKey)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/items/{Segment(itemKey)}/board");

    // Inspection (SHIP-1398): the page opens on its Overview.
    public static string InspectionMetrics(string baseUrl, string projectKey)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/inspection");

    public static string Findings(string baseUrl, string projectKey)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/findings");

    // Ways of working (the prompts page), with one prompt open when wireKey (its camelCase key, "guide") is given.
    public static string Prompts(string baseUrl, string projectKey, string? wireKey = null)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/ways-of-working" + (wireKey is null ? "" : $"?prompt={Segment(wireKey)}"));

    // One tab of Project settings, such as general or demos.
    public static string ProjectSettings(string baseUrl, string projectKey, string tab)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/settings/{Segment(tab)}");

    public static string Rituals(string baseUrl, string projectKey)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/rituals");

    // One ritual and its runs.
    public static string Ritual(string baseUrl, string projectKey, Guid ritualId)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/rituals/{ritualId}");

    // One ritual with one of its runs open.
    public static string RitualRun(string baseUrl, string projectKey, Guid ritualId, Guid runId)
        => Join(baseUrl, $"/p/{Segment(projectKey)}/rituals/{ritualId}?run={runId}");

    // The planning view of the stories backlog.
    public static string Planning(string baseUrl, string projectKey)
        => Backlog(baseUrl, projectKey, "stories", "planning");

    private static string Join(string baseUrl, string path) => baseUrl.TrimEnd('/') + path;

    private static string Segment(string value) => Uri.EscapeDataString(value);
}
