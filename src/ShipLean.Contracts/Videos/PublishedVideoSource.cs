namespace ShipLean.Contracts.Videos;

// Where a published video is recorded: an item_video row, a sprint's or a Feature's demo, or a demo video a remade one of those replaced.
public enum PublishedVideoSource
{
    ItemVideo,
    SprintDemo,
    ReplacedSprintDemo,
    FeatureDemo,
    ReplacedFeatureDemo,
}
