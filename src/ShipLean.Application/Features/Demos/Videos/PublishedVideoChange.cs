using ShipLean.Contracts.Events;
using ShipLean.Contracts.Videos;

namespace ShipLean.Application.Features.Demos.Videos;

// The event a change to a published video publishes: its sprint's demo, its Feature's demo, or else the item's attachments.
internal static class PublishedVideoChange
{
    public static ProjectEvent Of(PublishedVideo video)
    {
        if (video.SprintId is { } sprintId)
        {
            return new SprintDemoChanged(video.ProjectId, sprintId);
        }

        return video.FeatureId is { } featureId
            ? new FeatureDemoChanged(video.ProjectId, featureId)
            : new AttachmentsChanged(video.ProjectId, video.ItemId);
    }
}
