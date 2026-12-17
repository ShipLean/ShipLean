using System.Data.Common;
using System.Text;
using ShipLean.Contracts.Attachments;
using ShipLean.TestSupport.Contracts.Blobs;
using ShipLean.Contracts.Errors;
using Shouldly;

namespace ShipLean.TestSupport.Contracts.Attachments;

// Behaviour every IAttachmentStore must have, whatever it stores data in. Users are the seeded Joel and Priya.
[TestFixture]
public abstract class AttachmentStoreContract
{
    private static readonly Guid Joel = SeedIds.Users.Joel;
    private static readonly Guid Priya = SeedIds.Users.Priya;

    protected abstract IAttachmentStore CreateStore(Guid actorId);

    protected abstract Task<Guid> ArrangeWorkItemAsync();

    // A Feature: the only kind of item whose files can be marked as screen mock-ups.
    protected abstract Task<Guid> ArrangeFeatureAsync();

    [Test]
    public async Task Open_WhenAdded_ShouldReturnTheSameBytes()
    {
        var workItem = await ArrangeWorkItemAsync();
        var store = CreateStore(Joel);

        var added = await store.AddAsync(workItem, "notes.txt", "text/plain", Bytes("hello bytes"));
        var (attachment, content) = await store.OpenAsync(added.Id);

        await using var stream = content.Content;
        (await new StreamReader(stream).ReadToEndAsync()).ShouldBe("hello bytes");
        content.ContentType.ShouldBe("text/plain");
        attachment.Id.ShouldBe(added.Id);
        added.Name.ShouldBe("notes.txt");
        added.ContentType.ShouldBe("text/plain");
        added.SizeBytes.ShouldBe(11);
        added.UploadedBy.ShouldNotBeNull().Id.ShouldBe(Joel);
        added.DownloadUrl.ShouldBe($"/api/attachments/{added.Id}/content");
        added.CreatedLabel.ShouldNotBeNullOrWhiteSpace();
        (await store.ListAsync(workItem)).Select(a => a.Id).ShouldBe([added.Id]);
    }

    [Test]
    public async Task Add_WhenWorkItemIsUnknown_ShouldBeNotFound()
    {
        var store = CreateStore(Joel);

        var error = await Should.ThrowAsync<ApiException>(() => store.AddAsync(Guid.NewGuid(), "a.txt", "text/plain", Bytes("x")));

        error.Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Open_WhenUnknown_ShouldBeNotFound()
    {
        var error = await Should.ThrowAsync<ApiException>(() => CreateStore(Joel).OpenAsync(Guid.NewGuid()));

        error.Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Open_WhenArchived_ShouldBeNotFound()
    {
        var workItem = await ArrangeWorkItemAsync();
        var store = CreateStore(Joel);
        var kept = await store.AddAsync(workItem, "kept.txt", "text/plain", Bytes("kept"));
        var gone = await store.AddAsync(workItem, "gone.txt", "text/plain", Bytes("gone"));

        await store.ArchiveAsync(gone.Id);

        var error = await Should.ThrowAsync<ApiException>(() => store.OpenAsync(gone.Id));
        error.Code.ShouldBe(ApiErrorCodes.NotFound);
        (await store.ListAsync(workItem)).Select(a => a.Id).ShouldBe([kept.Id]);
    }

    [Test]
    public async Task Import_WhenRerun_ShouldUpdateNotDuplicate()
    {
        var workItem = await ArrangeWorkItemAsync();
        var store = CreateStore(Joel);
        var created = new DateTimeOffset(2025, 3, 2, 9, 30, 0, TimeSpan.Zero);
        var first = await store.ImportAsync(workItem, Imported("20001", "shot.png", created), Bytes("old"));

        var second = await store.ImportAsync(workItem, Imported("20001", "shot-v2.png", created.AddDays(2)), Bytes("newer bytes"));

        second.ShouldBe(first);
        var listed = await store.ListAsync(workItem);
        listed.Count.ShouldBe(1);
        listed[0].Name.ShouldBe("shot-v2.png");
        listed[0].SizeBytes.ShouldBe(11);
        listed[0].CreatedAt.ShouldBe(created);
        var (_, content) = await store.OpenAsync(first);
        await using var stream = content.Content;
        (await new StreamReader(stream).ReadToEndAsync()).ShouldBe("newer bytes");
    }

    [Test]
    public async Task Import_WhenRerunStreamFails_ShouldKeepTheOldBytes()
    {
        var workItem = await ArrangeWorkItemAsync();
        var store = CreateStore(Joel);
        var created = new DateTimeOffset(2025, 3, 2, 9, 30, 0, TimeSpan.Zero);
        var id = await store.ImportAsync(workItem, Imported("20002", "shot.png", created), Bytes("old"));

        await Should.ThrowAsync<IOException>(() => store.ImportAsync(workItem, Imported("20002", "shot-v2.png", created), new FailingStream("partial")));

        var listed = (await store.ListAsync(workItem)).ShouldHaveSingleItem();
        listed.Name.ShouldBe("shot.png");
        listed.SizeBytes.ShouldBe(3);
        var (_, content) = await store.OpenAsync(id);
        await using var stream = content.Content;
        (await new StreamReader(stream).ReadToEndAsync()).ShouldBe("old");
    }

    [Test]
    public async Task Import_WhenArchivedThenRerun_ShouldStayHidden()
    {
        var workItem = await ArrangeWorkItemAsync();
        var store = CreateStore(Joel);
        var created = new DateTimeOffset(2025, 3, 2, 9, 30, 0, TimeSpan.Zero);
        var id = await store.ImportAsync(workItem, Imported("20003", "shot.png", created), Bytes("old"));
        await store.ArchiveAsync(id);

        var again = await store.ImportAsync(workItem, Imported("20003", "shot.png", created), Bytes("old"));

        again.ShouldBe(id);
        (await store.ListAsync(workItem)).ShouldBeEmpty();
        var error = await Should.ThrowAsync<ApiException>(() => store.OpenAsync(id));
        error.Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Import_WhenImported_ShouldKeepTheUploaderAndCreatedTime()
    {
        var workItem = await ArrangeWorkItemAsync();
        var store = CreateStore(Joel);
        var created = new DateTimeOffset(2025, 3, 2, 9, 30, 0, TimeSpan.Zero);

        var byUser = await store.ImportAsync(workItem, Imported("1", "a.png", created, Priya), Bytes("a"));
        var byNobody = await store.ImportAsync(workItem, Imported("2", "b.png", created.AddHours(1)), Bytes("b"));

        var listed = await store.ListAsync(workItem);
        listed.Select(a => a.Id).ShouldBe([byUser, byNobody]);
        listed[0].UploadedBy.ShouldNotBeNull().Id.ShouldBe(Priya);
        listed[0].CreatedAt.ShouldBe(created);
        listed[1].UploadedBy.ShouldBeNull();
    }

    [Test]
    public async Task Stage_ShouldChangeNoRow()
    {
        var workItem = await ArrangeWorkItemAsync();
        var store = CreateStore(Joel);
        var old = await store.AddAsync(workItem, "a.txt", "text/plain", Bytes("old"));

        var staged = await store.StageAsync(workItem, "a.txt", "text/plain", Bytes("new"));

        staged.Name.ShouldBe("a.txt");
        staged.SizeBytes.ShouldBe(3);
        staged.WorkItemId.ShouldBe(workItem);
        (await store.ListAsync(workItem)).Select(a => a.Id).ShouldBe([old.Id]);
        await using var stream = (await store.OpenAsync(old.Id)).Content.Content;
        (await new StreamReader(stream).ReadToEndAsync()).ShouldBe("old");
    }

    [Test]
    public async Task Commit_ShouldReplaceEverySameNameRowTogether()
    {
        var workItem = await ArrangeWorkItemAsync();
        var store = CreateStore(Joel);
        var oldA = await store.AddAsync(workItem, "a.txt", "text/plain", Bytes("old a"));
        var oldB = await store.AddAsync(workItem, "b.txt", "text/plain", Bytes("old b"));
        var kept = await store.AddAsync(workItem, "keep.txt", "text/plain", Bytes("kept"));
        var newA = await store.StageAsync(workItem, "a.txt", "text/plain", Bytes("new a"));
        var newB = await store.StageAsync(workItem, "b.txt", "text/plain", Bytes("new b"));
        var newC = await store.StageAsync(workItem, "c.txt", "text/plain", Bytes("new c"));

        var committed = await store.CommitStagedAsync(workItem, [newA, newB, newC]);

        committed.Select(a => a.Id).ShouldBe([newA.Id, newB.Id, newC.Id]);
        (await store.ListAsync(workItem)).Select(a => a.Id).OrderBy(i => i).ShouldBe(new[] { kept.Id, newA.Id, newB.Id, newC.Id }.OrderBy(i => i));
        foreach (var gone in new[] { oldA.Id, oldB.Id })
        {
            (await Should.ThrowAsync<ApiException>(() => store.OpenAsync(gone))).Code.ShouldBe(ApiErrorCodes.NotFound);
        }

        await using var stream = (await store.OpenAsync(newA.Id)).Content.Content;
        (await new StreamReader(stream).ReadToEndAsync()).ShouldBe("new a");
    }

    [Test]
    public async Task Commit_WhenHookThrows_ShouldLeaveTheOldRowsLiveAndNoNewRow()
    {
        var workItem = await ArrangeWorkItemAsync();
        var store = CreateStore(Joel);
        var oldA = await store.AddAsync(workItem, "a.txt", "text/plain", Bytes("old a"));
        var newA = await store.StageAsync(workItem, "a.txt", "text/plain", Bytes("new a"));
        var newB = await store.StageAsync(workItem, "b.txt", "text/plain", Bytes("new b"));

        await Should.ThrowAsync<InvalidOperationException>(() => store.CommitStagedAsync(workItem, [newA, newB], (_, _) => throw new InvalidOperationException("hook failed")));

        (await store.ListAsync(workItem)).Select(a => a.Id).ShouldBe([oldA.Id]);
        (await Should.ThrowAsync<ApiException>(() => store.OpenAsync(newA.Id))).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Commit_ShouldRunTheHookAfterTheRowsAreWritten()
    {
        var workItem = await ArrangeWorkItemAsync();
        var store = CreateStore(Joel);
        var staged = await store.StageAsync(workItem, "a.txt", "text/plain", Bytes("a"));
        var calls = new List<DbTransaction?>();

        await store.CommitStagedAsync(workItem, [staged], (transaction, _) =>
        {
            calls.Add(transaction);
            return Task.CompletedTask;
        });

        calls.Count.ShouldBe(1);
        calls[0].ShouldNotBeNull();
        (await store.ListAsync(workItem)).Select(a => a.Id).ShouldBe([staged.Id]);
    }

    [Test]
    public async Task Commit_WhenNameRepeated_ShouldBeValidationAndChangeNothing()
    {
        var workItem = await ArrangeWorkItemAsync();
        var store = CreateStore(Joel);
        var old = await store.AddAsync(workItem, "a.txt", "text/plain", Bytes("old"));
        var first = await store.StageAsync(workItem, "a.txt", "text/plain", Bytes("one"));
        var second = await store.StageAsync(workItem, "a.txt", "text/plain", Bytes("two"));
        var hookRan = false;

        var error = await Should.ThrowAsync<ApiException>(() => store.CommitStagedAsync(workItem, [first, second], (_, _) =>
        {
            hookRan = true;
            return Task.CompletedTask;
        }));

        error.Code.ShouldBe(ApiErrorCodes.Validation);
        hookRan.ShouldBeFalse();
        (await store.ListAsync(workItem)).Select(a => a.Id).ShouldBe([old.Id]);
    }

    private static ImportedAttachment Imported(string id, string name, DateTimeOffset createdAt, Guid? uploader = null)
        => new("jira", id, name, "image/png", 0, uploader, createdAt);

    private static MemoryStream Bytes(string text) => new(Encoding.UTF8.GetBytes(text));

    [Test]
    public async Task SetScreenMockup_WhenMarkingAPictureOnAFeature_ShouldReturnAndListItMarked()
    {
        var feature = await ArrangeFeatureAsync();
        var store = CreateStore(Joel);
        var added = await store.AddAsync(feature, "home.png", "image/png", Bytes("png"));

        var marked = await store.SetScreenMockupAsync(added.Id, true);

        added.ScreenMockup.ShouldBeFalse();
        marked.ScreenMockup.ShouldBeTrue();
        (await store.ListAsync(feature)).Single().ScreenMockup.ShouldBeTrue();
        (await store.OpenAsync(added.Id)).Attachment.ScreenMockup.ShouldBeTrue();
    }

    [Test]
    public async Task SetScreenMockup_WhenMarkingAnHtmlPage_ShouldMarkIt()
    {
        var feature = await ArrangeFeatureAsync();
        var store = CreateStore(Joel);
        var added = await store.AddAsync(feature, "page.html", "text/html", Bytes("<p>hi</p>"));

        (await store.SetScreenMockupAsync(added.Id, true)).ScreenMockup.ShouldBeTrue();
    }

    [Test]
    public async Task SetScreenMockup_WhenMarkingOnAStory_ShouldBeValidation()
    {
        var story = await ArrangeWorkItemAsync();
        var store = CreateStore(Joel);
        var added = await store.AddAsync(story, "home.png", "image/png", Bytes("png"));

        var error = await Should.ThrowAsync<ApiException>(() => store.SetScreenMockupAsync(added.Id, true));

        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Message.ShouldBe("Only a Feature's files can be screen mock-ups.");
        (await store.ListAsync(story)).Single().ScreenMockup.ShouldBeFalse();
    }

    [Test]
    public async Task SetScreenMockup_WhenMarkingAZip_ShouldBeValidation()
    {
        var feature = await ArrangeFeatureAsync();
        var store = CreateStore(Joel);
        var added = await store.AddAsync(feature, "bundle.zip", "application/zip", Bytes("zip"));

        var error = await Should.ThrowAsync<ApiException>(() => store.SetScreenMockupAsync(added.Id, true));

        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Message.ShouldBe("Only a picture or an HTML page can be a screen mock-up.");
    }

    [Test]
    public async Task SetScreenMockup_WhenUnmarkingOrRepeating_ShouldWorkAndChangeNothingElse()
    {
        var feature = await ArrangeFeatureAsync();
        var store = CreateStore(Joel);
        var added = await store.AddAsync(feature, "home.png", "image/png", Bytes("png"), screenMockup: true);

        var again = await store.SetScreenMockupAsync(added.Id, true);
        var cleared = await store.SetScreenMockupAsync(added.Id, false);
        var clearedAgain = await store.SetScreenMockupAsync(added.Id, false);

        added.ScreenMockup.ShouldBeTrue();
        again.ScreenMockup.ShouldBeTrue();
        cleared.ScreenMockup.ShouldBeFalse();
        clearedAgain.ScreenMockup.ShouldBeFalse();
        cleared.Id.ShouldBe(added.Id);
        (await store.ListAsync(feature)).Single().Id.ShouldBe(added.Id);
    }

    [Test]
    public async Task SetScreenMockup_WhenUnknownOrArchived_ShouldBeNotFound()
    {
        var feature = await ArrangeFeatureAsync();
        var store = CreateStore(Joel);
        var added = await store.AddAsync(feature, "home.png", "image/png", Bytes("png"));
        await store.ArchiveAsync(added.Id);

        foreach (var id in new[] { added.Id, Guid.NewGuid() })
        {
            (await Should.ThrowAsync<ApiException>(() => store.SetScreenMockupAsync(id, false))).Code.ShouldBe(ApiErrorCodes.NotFound);
        }
    }

    [Test]
    public async Task Add_WhenScreenMockupTrue_ShouldStoreItMarkedAndWhenRefusedStoreNothing()
    {
        var feature = await ArrangeFeatureAsync();
        var story = await ArrangeWorkItemAsync();
        var store = CreateStore(Joel);

        var marked = await store.AddAsync(feature, "home.png", "image/png", Bytes("png"), screenMockup: true);
        var onStory = await Should.ThrowAsync<ApiException>(() => store.AddAsync(story, "home.png", "image/png", Bytes("png"), screenMockup: true));
        var zip = await Should.ThrowAsync<ApiException>(() => store.AddAsync(feature, "bundle.zip", "application/zip", Bytes("zip"), screenMockup: true));

        marked.ScreenMockup.ShouldBeTrue();
        onStory.Code.ShouldBe(ApiErrorCodes.Validation);
        zip.Code.ShouldBe(ApiErrorCodes.Validation);
        (await store.ListAsync(story)).ShouldBeEmpty();
        (await store.ListAsync(feature)).Select(a => a.Name).ShouldBe(["home.png"]);
    }

    [Test]
    public async Task Add_WhenReplacingAMarkedFile_ShouldKeepTheMarkUnlessToldOtherwise()
    {
        var feature = await ArrangeFeatureAsync();
        var store = CreateStore(Joel);
        await store.AddAsync(feature, "home.png", "image/png", Bytes("v1"), screenMockup: true);

        var kept = await store.AddAsync(feature, "home.png", "image/png", Bytes("v2"));
        var cleared = await store.AddAsync(feature, "home.png", "image/png", Bytes("v3"), screenMockup: false);
        var stays = await store.AddAsync(feature, "home.png", "image/png", Bytes("v4"));

        kept.ScreenMockup.ShouldBeTrue();
        cleared.ScreenMockup.ShouldBeFalse();
        stays.ScreenMockup.ShouldBeFalse();
        (await store.ListAsync(feature)).Single().Id.ShouldBe(stays.Id);
    }

    [Test]
    public async Task Add_WhenNewNameAndNoValue_ShouldBeUnmarked()
    {
        var feature = await ArrangeFeatureAsync();
        var store = CreateStore(Joel);
        await store.AddAsync(feature, "home.png", "image/png", Bytes("v1"), screenMockup: true);

        var other = await store.AddAsync(feature, "other.png", "image/png", Bytes("v1"));

        other.ScreenMockup.ShouldBeFalse();
    }

    [Test]
    public async Task Commit_WhenStagedWithAMarkOrReplacingAMarkedFile_ShouldApplyThem()
    {
        var feature = await ArrangeFeatureAsync();
        var store = CreateStore(Joel);
        await store.AddAsync(feature, "keep.png", "image/png", Bytes("old"), screenMockup: true);
        await store.AddAsync(feature, "drop.png", "image/png", Bytes("old"), screenMockup: true);
        var keep = await store.StageAsync(feature, "keep.png", "image/png", Bytes("new"));
        var drop = await store.StageAsync(feature, "drop.png", "image/png", Bytes("new"), screenMockup: false);
        var fresh = await store.StageAsync(feature, "fresh.png", "image/png", Bytes("new"), screenMockup: true);
        var plain = await store.StageAsync(feature, "plain.png", "image/png", Bytes("new"));

        var committed = await store.CommitStagedAsync(feature, [keep, drop, fresh, plain]);

        committed.Select(a => a.ScreenMockup).ShouldBe([true, false, true, false]);
    }

    [Test]
    public async Task Commit_WhenStagedMarkIsRefused_ShouldChangeNothing()
    {
        var story = await ArrangeWorkItemAsync();
        var store = CreateStore(Joel);
        var old = await store.AddAsync(story, "home.png", "image/png", Bytes("old"));
        var staged = await store.StageAsync(story, "home.png", "image/png", Bytes("new"), screenMockup: true);

        var error = await Should.ThrowAsync<ApiException>(() => store.CommitStagedAsync(story, [staged]));

        error.Code.ShouldBe(ApiErrorCodes.Validation);
        (await store.ListAsync(story)).Select(a => a.Id).ShouldBe([old.Id]);
    }
}
