using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Usage;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Blobs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;

namespace ShipLean.WebApi.Tests.WorkItemDetails.Attachments;

// What the web records for marking: attachment.mockup_marked with enabled, and screen_mockup on attachment.added. Never a name or a key.
[TestFixture]
public class ScreenMockupUsageApiTests : ApiFixture
{
    private static readonly string BlobRoot = Path.Combine(Path.GetTempPath(), $"shiplean-blobs-{Guid.NewGuid():N}");

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IBlobStore>(new LocalDiskBlobStore(BlobRoot));

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    [OneTimeTearDown]
    public void DeleteBlobs()
    {
        if (Directory.Exists(BlobRoot))
        {
            Directory.Delete(BlobRoot, recursive: true);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ScreenMockup_WhenToggled_ShouldTrackMockupMarkedWithEnabled(bool enabled)
    {
        var url = await NewFeatureUrlAsync();
        var uploaded = await AttachmentUploads.UploadAsync(Client, url, "home.png", "image/png", ScreenMockupFeatures.Picture);
        Recorder.Clear();

        using var response = await Api.PostJsonAsync($"api/attachments/{uploaded.Id}/screen-mockup", new ScreenMockupRequest(enabled));

        response.EnsureSuccessStatusCode();
        var tracked = Recorder.Events.Where(e => e.Name == UsageEventNames.AttachmentMockupMarked).ShouldHaveSingleItem();
        tracked.Outcome.ShouldBe(UsageOutcome.Ok);
        tracked.Properties[UsageProps.Enabled].ShouldBe(enabled);
        tracked.Properties.Keys.ShouldNotContain("name");
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Upload_WhenScreenMockupGiven_ShouldTrackAttachmentAddedWithIt(bool screenMockup)
    {
        var url = await NewFeatureUrlAsync();
        Recorder.Clear();

        await AttachmentUploads.UploadAsync(Client, $"{url}?screenMockup={(screenMockup ? "true" : "false")}", "home.png", "image/png", ScreenMockupFeatures.Picture);

        var tracked = Recorder.Events.Where(e => e.Name == UsageEventNames.AttachmentAdded).ShouldHaveSingleItem();
        tracked.Properties[UsageProps.ScreenMockup].ShouldBe(screenMockup);
    }

    private async Task<string> NewFeatureUrlAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        return ScreenMockupFeatures.UploadUrl(await ScreenMockupFeatures.InsertAsync(connection, "feature"));
    }
}
