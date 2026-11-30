namespace ShipLean.Contracts.Refs;

// What a work item type is called and which types sit at the story level (Story, Bug and Action item). Every lane asks here
// instead of naming the types itself.
public static class WorkItemTypeRules
{
    // The story-level type ids as the database stores them, for `= ANY(@storyLevel)` (Dapper/Npgsql bind it as text[]; it is not a string[] instance, because AG0018 bans the public array type).
    public static IReadOnlyList<string> StoryLevelDb { get; } = ["story", "bug", "action"];

    public static string Name(WorkItemTypeId type) => type switch
    {
        WorkItemTypeId.Story => "User Story",
        WorkItemTypeId.Action => "Action item",
        WorkItemTypeId.Bau => "BAU",
        _ => type.ToString(),
    };

    public static bool IsStoryLevel(WorkItemTypeId type) => type is WorkItemTypeId.Story or WorkItemTypeId.Bug or WorkItemTypeId.Action;

    // A BAU item is made by ShipLean and a meeting is added through Meetings; neither shows in a list or search result, and each is reached by its key, its id or a link.
    public static IReadOnlyList<string> HiddenDb { get; } = ["bau", "meeting"];

    public const string NotHiddenSql = "w.type NOT IN ('bau', 'meeting')";

    public static bool IsHidden(WorkItemTypeId type) => type is WorkItemTypeId.Bau or WorkItemTypeId.Meeting;

    // Why a hidden type is refused by the write that would create it by hand.
    public static string NotByHandMessage(WorkItemTypeId type)
        => type == WorkItemTypeId.Meeting ? "A meeting is added through Meetings, not as a work item." : "A BAU item is made by ShipLean, not by hand.";

    public static string NotInSprintMessage(WorkItemTypeId type)
        => type == WorkItemTypeId.Meeting ? "A meeting can't be in a sprint." : "A BAU item can't be in a sprint.";
}
