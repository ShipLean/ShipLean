namespace ShipLean.Contracts.Demos.Assets;

// What an upload link will save. AssetId null: a new asset. LeftOut names the fields of an edit that the agent did not give: the upload takes them from the live asset
// at that moment, so it never undoes a change made since the link was made. Fields still holds their values as they were then. None for an add and for a link made before this existed.
public sealed record DemoAssetDraft(Guid? AssetId, DemoAssetFields Fields, DemoAssetDraft.Left LeftOut = DemoAssetDraft.Left.None)
{
    [Flags]
    public enum Left
    {
        None = 0,
        Name = 1,
        Kind = 2,
        WhenToUse = 4,
        Source = 8,
    }
}
