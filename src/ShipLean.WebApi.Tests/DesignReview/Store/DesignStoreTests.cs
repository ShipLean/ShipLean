using Npgsql;
using ShipLean.Application.Database;
using ShipLean.Application.Features.WorkItemDetails.Attachments;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Identity;
using ShipLean.WebApi.Tests.WorkItems.Store;

namespace ShipLean.WebApi.Tests.DesignReview.Store;

// The attachment store's design mark: kept when a design is replaced, refused for a file that cannot be one, and the new version raised as a live event.
[TestFixture]
public class DesignStoreTests
{
    private ClonedDatabase _database = null!;
    private NpgsqlDataSource _dataSource = null!;
    private string _blobRoot = null!;
    private RecordingProjectEvents _events = null!;

    [OneTimeSetUp]
    public async Task CreateDatabase()
    {
        _database = await ShipLeanDatabase.CloneSeedAsync();
        _dataSource = NpgsqlDataSource.Create(DatabaseServices.PinUtc(_database.ConnectionString));
        _blobRoot = Path.Combine(Path.GetTempPath(), $"shiplean-blobs-{Guid.NewGuid():N}");
    }

    [OneTimeTearDown]
    public async Task DropDatabase()
    {
        await _dataSource.DisposeAsync();
        await _database.DisposeAsync();
        if (Directory.Exists(_blobRoot))
        {
            Directory.Delete(_blobRoot, recursive: true);
        }
    }

    private AttachmentStore CreateStore()
    {
        _events = new RecordingProjectEvents();
        return new AttachmentStore(
            _dataSource, new FixedCurrentUser(SeedIds.Users.Joel), new LocalDiskBlobStore(_blobRoot), TimeProvider.System,
            _events, new AttachmentLimits(AttachmentLimits.DefaultMaxBytes), new FixedViewerZone());
    }

    private async Task<Guid> ArrangeFeatureAsync()
    {
        await using var connection = await _database.OpenAsync();
        return await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").InsertAsync(connection);
    }

    private static MemoryStream Html(string text = "<html><body>design</body></html>") => new(System.Text.Encoding.UTF8.GetBytes(text));

    private IReadOnlyList<DesignReviewChanged> Versions() => [.. _events.Published.OfType<DesignReviewChanged>()];

    [Test]
    public async Task Store_WhenADesignIsReuploaded_ShouldKeepTheMarkAndRaiseItsVersion()
    {
        var store = CreateStore();
        var feature = await ArrangeFeatureAsync();
        var first = await store.AddAsync(feature, "review.html", "text/html", Html(), design: true);
        var second = await store.AddAsync(feature, "review.html", "text/html", Html("<html><body>two</body></html>"));
        var third = await store.AddAsync(feature, "review.html", "text/html", Html("<html><body>three</body></html>"), design: true);

        first.Design.ShouldBeTrue();
        second.Design.ShouldBeTrue();
        third.Design.ShouldBeTrue();
        Versions().Select(v => (v.Change, v.Version, v.DesignName, v.WorkItemId)).ShouldBe(
            [(DesignReviewChange.Version, (int?)1, "review.html", feature), (DesignReviewChange.Version, 2, "review.html", feature), (DesignReviewChange.Version, 3, "review.html", feature)]);
        (await store.ListAsync(feature)).Single().Design.ShouldBeTrue();
    }

    [Test]
    public async Task Store_WhenAFileIsNotMarked_ShouldRaiseNoVersion()
    {
        var store = CreateStore();
        var feature = await ArrangeFeatureAsync();
        var added = await store.AddAsync(feature, "plain.html", "text/html", Html());
        var cleared = await store.AddAsync(feature, "plain.html", "text/html", Html(), design: false);

        added.Design.ShouldBeFalse();
        cleared.Design.ShouldBeFalse();
        Versions().ShouldBeEmpty();
    }

    [Test]
    public async Task Store_WhenMarkingAMarkdownFile_ShouldRefuseNotADesign()
    {
        var store = CreateStore();
        var feature = await ArrangeFeatureAsync();
        var notes = await store.AddAsync(feature, "notes.md", "text/markdown", new MemoryStream("# Notes"u8.ToArray()));

        var onSet = await Should.ThrowAsync<ApiException>(() => store.SetDesignAsync(notes.Id, true));
        var onAdd = await Should.ThrowAsync<ApiException>(() => store.AddAsync(feature, "more.md", "text/markdown", new MemoryStream("# More"u8.ToArray()), design: true));

        onSet.Code.ShouldBe(ApiErrorCodes.NotADesign);
        onAdd.Code.ShouldBe(ApiErrorCodes.NotADesign);
        (await store.ListAsync(feature)).ShouldAllBe(a => !a.Design);
    }

    [Test]
    public async Task Store_WhenMarkingAPageOnAStory_ShouldRefuseNotADesign()
    {
        var store = CreateStore();
        Guid story;
        await using (var connection = await _database.OpenAsync())
        {
            story = await new WorkItemBuilder(SeedIds.Projects.Ship).InsertAsync(connection);
        }

        var page = await store.AddAsync(story, "page.html", "text/html", Html());

        var error = await Should.ThrowAsync<ApiException>(() => store.SetDesignAsync(page.Id, true));

        error.Code.ShouldBe(ApiErrorCodes.NotADesign);
    }

    [Test]
    public async Task Store_WhenMarkingAndUnmarking_ShouldKeepTheScreenMockupMarkApart()
    {
        var store = CreateStore();
        var feature = await ArrangeFeatureAsync();
        var page = await store.AddAsync(feature, "both.html", "text/html", Html(), screenMockup: true);

        var marked = await store.SetDesignAsync(page.Id, true);
        var unmarked = await store.SetDesignAsync(page.Id, false);

        (marked.Design, marked.ScreenMockup).ShouldBe((true, true));
        (unmarked.Design, unmarked.ScreenMockup).ShouldBe((false, true));
    }
}
