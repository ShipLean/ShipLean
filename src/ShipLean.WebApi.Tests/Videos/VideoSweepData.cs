using Dapper;
using Npgsql;
using ShipLean.TestSupport;

namespace ShipLean.WebApi.Tests.Videos;

// A video attachment on SHIP-90 with its item_video row, for the retry route keyed by the attachment id: a made-up id is a 404 from the access check,
// which would hide whether the check runs. Its YouTube state is 'none', so the allowed leg gets 409 (nothing to retry) and the publisher never picks it up.
internal static class VideoSweepData
{
    public static readonly Guid Attachment = new("0a2e0000-0000-7000-8000-000000000101");
    public static readonly Guid Video = new("0a2e0000-0000-7000-8000-000000000102");

    public static async Task InsertAsync(NpgsqlConnection connection)
    {
        await connection.ExecuteAsync(
            """
            INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, uploaded_by, created_at)
            VALUES (@Attachment, @item, 'sweep-video.mp4', 'video/mp4', 1, 'sweep/videos/sweep-video.mp4', @user, now());
            INSERT INTO item_video (id, work_item_id, title, description, attachment_id, requested_by, delivered_at)
            VALUES (@Video, @item, 'Sweep video', '', @Attachment, @user, now());
            """,
            new { Attachment, Video, item = SeedIds.WorkItems.Ship90, user = SeedIds.Users.Joel });
    }
}
