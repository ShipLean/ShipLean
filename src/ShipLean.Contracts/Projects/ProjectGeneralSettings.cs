namespace ShipLean.Contracts.Projects;

// AgentConnections are the connections the admin can pick (plus the saved choice, flagged, if it was archived); RepoBaseBranch
// is as saved, null meaning main; HolidayCountry is the ISO code of the country whose public holidays the project skips, null meaning None. BugSeverityWeights maps
// a bug's severity (1 critical to 4 low) to its weight in Inspection's weighted escaping-bug count (SHIP-1398 item D16; default 8/4/2/1). UiSourceFolders are the folders of user interface code, each a path from the repository root; empty by default. MeetingsEnabled is the project's Meetings switch and DesignEnabled its Design switch (off by default). DesignReviewEnabled is the design review switch (off by default; inert while Design is off). RitualsEnabled is the Rituals switch (off by default; turning it on needs a live agent connection). SprintsEnabled is the sprints switch (on by default).
// FindingsEnabled is the Findings switch, off by default. FindingsAppName is the name its app sends, and is empty until one is saved.
public sealed record ProjectGeneralSettings(
    string Key,
    string Name,
    string Description,
    IReadOnlyList<int> WorkingDays,
    Guid? AgentConnectionId,
    string? RepoUrl,
    string? RepoBaseBranch,
    string? HolidayCountry,
    IReadOnlyList<AgentConnectionOption> AgentConnections,
    IReadOnlyDictionary<int, int> BugSeverityWeights,
    IReadOnlyList<string> UiSourceFolders,
    bool MeetingsEnabled,
    bool DesignEnabled = false,
    bool DesignReviewEnabled = false,
    bool RitualsEnabled = false,
    bool SprintsEnabled = true,
    bool FindingsEnabled = false,
    string? FindingsAppName = null);
