using ShipLean.Contracts;
using ShipLean.TestSupport.AccessSweep;

namespace ShipLean.WebApi.Tests.Videos;

// Retrying a video's YouTube send: any member of the item's project. The row names VideoSweepData's attachment.
public sealed class VideoSweepRows : IAccessSweepRows
{
    public IEnumerable<AccessSweepRow> Rows =>
    [
        new("POST", "api/attachments/{id:guid}/youtube/retry", ProjectRole.Member, Url: $"api/attachments/{VideoSweepData.Attachment}/youtube/retry"),
    ];
}
