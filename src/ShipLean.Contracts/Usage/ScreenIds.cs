namespace ShipLean.Contracts.Usage;

// Every client route id: the keys of routeDefs in src/ShipLean.Client/src/routes.ts. A test parses the client file and fails on drift.
public static class ScreenIds
{
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        "login", "newProject", "instanceSettings", "profile", "importStart", "storiesBacklog", "featuresBacklog",
        "epicsBacklog", "workItem", "workItemAttachment", "agentRun", "featureBoard", "featureTimeline", "storiesBoard", "featuresBoard", "epicsBoard",
        "sprints", "sprintBacklog", "taskboard", "capacity", "sprintRetro", "sprintDemo", "retros", "retroFeatures", "retroItem", "retroInsights", "jiraImport",
        "projectSettings", "authorize", "mobileSignIn", "taskChanges", "inspectionMetrics",
        "projectSettingsIndex", "waysOfWorking", "meetings", "meeting", "rituals", "ritualNew", "ritual", "ritualEdit", "designOverview", "designTokens", "designMockups", "designMockup",
        "taskBoards", "noFeatureBoard", "featureDemo", "findings",
    };
}
