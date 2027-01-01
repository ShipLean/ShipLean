namespace ShipLean.AcceptanceTests.Harness;

public static partial class Links
{
    public static string TaskBoards(string projectKey) => $"/p/{projectKey}/task-boards";

    // The task board of the work that has no Feature.
    public static string NoFeatureBoard(string projectKey) => $"{TaskBoards(projectKey)}/none";
}
