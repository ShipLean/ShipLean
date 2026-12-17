using Npgsql;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;

namespace ShipLean.WebApi.Tests.WorkItemDetails.Attachments;

// The arranged items and files for the screen mock-up marking tests: a fresh Feature or story in SHIP per test.
internal static class ScreenMockupFeatures
{
    public static readonly byte[] Picture = [0x89, 0x50, 0x4E, 0x47, 1, 2, 3];

    public static Task<Guid> InsertAsync(NpgsqlConnection connection, string type)
        => new WorkItemBuilder(SeedIds.Projects.Ship).WithType(type).InsertAsync(connection);

    public static string UploadUrl(Guid workItemId) => $"api/work-items/{workItemId}/attachments";
}
