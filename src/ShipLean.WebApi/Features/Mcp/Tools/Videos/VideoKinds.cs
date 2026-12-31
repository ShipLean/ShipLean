using ShipLean.Contracts.Videos;

namespace ShipLean.WebApi.Features.Mcp.Tools.Videos;

// video_kind on the delete and visibility usage events. A replaced demo video counts as its demo's kind.
internal static class VideoKinds
{
    public static string Of(PublishedVideoSource source) => source switch
    {
        PublishedVideoSource.ItemVideo => "itemVideo",
        PublishedVideoSource.FeatureDemo or PublishedVideoSource.ReplacedFeatureDemo => "featureDemo",
        _ => "sprintDemo",
    };
}
