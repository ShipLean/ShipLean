namespace ShipLean.AcceptanceTests.Harness;

public static partial class Links
{
    // A Feature's Demo page: /p/:key/items/:itemKey/demo, as routes.ts builds it.
    public static string FeatureDemo(string projectKey, string featureKey) => $"{WorkItem(projectKey, featureKey)}/demo";
}
