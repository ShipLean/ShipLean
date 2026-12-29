namespace ShipLean.Contracts.Videos;

// Where a published video is recorded: an item_video row, a sprint's demo, or a demo video a remade demo replaced.
public enum PublishedVideoSource
{
    ItemVideo,
    SprintDemo,
    ReplacedSprintDemo,
}
