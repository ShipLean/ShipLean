using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Application.Features.Demos.Assets;
using ShipLean.Application.Storage;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Auth.Proxy;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Demos.Assets;

// The two anonymous link routes over the real asset reads, writes, files and tokens. A link acts as its user, takes the role when it is used, and answers every refusal
// the same 404. A download can be repeated; an upload works once, is given back when nothing was saved, and is never given back after a save that committed.
// The limit is 2 MB. A project of its own for each test.
[TestFixture]
public class DemoAssetTransferTests : McpFixture
{
    private const long Limit = 2 * 1024 * 1024;

    private const string Agent = "Test Agent (unverified)";

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private static readonly byte[] Song = [10, 11, 12, 13, 14, 15, 16, 17, 18, 19];

    private readonly ProxyTokenReaderTests.LogLines _logs = new();

    private readonly SaveThenFail _fault = new();

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.AddSingleton(new AttachmentLimits(Limit));
        // The real writes, which can be told to fail once after a save has committed: what a lost connection looks like from outside.
        services.AddSingleton(_fault);
        services.RemoveAll<IDemoAssetWrites>();
        services.AddScoped<IDemoAssetWrites>(sp => new CommitThenFailWrites(ActivatorUtilities.CreateInstance<DemoAssetWrites>(sp), _fault));
        services.RemoveAll<IBlobStore>();
        services.AddSingleton<IBlobStore>(new FailingBlobStore(new InMemoryBlobStore(), _fault));
        services.RemoveAll<ILoggerFactory>();
        services.AddSingleton<ILoggerFactory>(new LoggerFactory([_logs]));
    };

    private RecordingUsageEvents Usage => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    [SetUp]
    public void ResetFault() => _fault.Reset();

    private async Task<ArrangedProject> ProjectAsync()
    {
        await using var database = await OpenDatabaseAsync();
        return await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member));
    }

    private async Task<(Guid AssetId, Guid AttachmentId)> AssetAsync(ArrangedProject project, string name = "Bed", DemoAssetKind kind = DemoAssetKind.Music, string fileName = "bed.mp3", byte[]? bytes = null)
    {
        await using var database = await OpenDatabaseAsync();
        return await new DemoAssetBuilder(project.Id).WithName(name).OfKind(kind).WithNote("Under a voice.").WithFile(fileName, "audio/mpeg", bytes ?? Song)
            .InsertAsync(database, Host.Services.GetRequiredService<IBlobStore>());
    }

    private async Task<string> DownloadLinkAsync(ArrangedProject project, Guid attachmentId, Guid? user = null, TimeSpan? lifetime = null)
    {
        using var scope = Host.Services.CreateScope();
        var issued = await scope.ServiceProvider.GetRequiredService<IProjectTransferTokens>().IssueAsync(
            new NewProjectTransfer(ProjectTransferKind.DemoAsset, project.Id, attachmentId, null, "bed.mp3", "audio/mpeg", user ?? SeedIds.Users.Joel, null, Agent, lifetime));
        return new Uri(DemoAssetLinks.Download("http://link.test", issued.Token)).PathAndQuery;
    }

    private async Task<string> UploadLinkAsync(ArrangedProject project, DemoAssetDraft draft, string fileName = "new.mp3", string contentType = "audio/mpeg", Guid? user = null, TimeSpan? lifetime = null)
    {
        using var scope = Host.Services.CreateScope();
        var issued = await scope.ServiceProvider.GetRequiredService<IProjectTransferTokens>().IssueAsync(
            new NewProjectTransfer(ProjectTransferKind.DemoAssetUpload, project.Id, null, draft, fileName, contentType, user ?? SeedIds.Users.Joel, null, Agent, lifetime));
        return new Uri(DemoAssetLinks.Upload("http://link.test", issued.Token)).PathAndQuery;
    }

    private static DemoAssetDraft NewAsset(string name = "Fresh bed", string? note = "Under a voice.", string? source = "Own work")
        => new(null, new DemoAssetFields(name, DemoAssetKind.Music, note, source));

    private async Task<IReadOnlyList<DemoAssetFile>> FilesAsync(ArrangedProject project)
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IDemoAssets>().FilesAsync(project.Id);
    }

    private async Task<int> AttachmentCountAsync(ArrangedProject project)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM attachment WHERE project_id = @id", new { id = project.Id });
    }

    private async Task<byte[]> BytesOfAsync(ArrangedProject project, Guid attachmentId)
    {
        using var scope = Host.Services.CreateScope();
        var content = await scope.ServiceProvider.GetRequiredService<IDemoAssetFiles>().OpenExactAsync(project.Id, attachmentId);
        await using var stream = content.Content;
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);
        return buffer.ToArray();
    }

    private async Task SqlAsync(string sql, object parameters)
    {
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync(sql, parameters);
    }

    private Task<HttpResponseMessage> PutAsync(string path, byte[] bytes) => Client.PutAsync(path, new ByteArrayContent(bytes));

    // A body of no declared length: chunked, so only counting the bytes can refuse it.
    private Task<HttpResponseMessage> PutChunkedAsync(string path, byte[] bytes)
    {
        using var content = new StreamContent(new MemoryStream(bytes));
        content.Headers.ContentLength = null;
        var request = new HttpRequestMessage(HttpMethod.Put, path) { Content = content };
        request.Headers.TransferEncodingChunked = true;
        return Client.SendAsync(request);
    }

    // The whole of a 404: its body and every header but the ones that differ by request (the date and a trace or request id).
    private static async Task<string> BodyOfAsync(HttpResponseMessage response, string message)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var body = await response.Content.ReadAsStringAsync();
        var error = JsonSerializer.Deserialize<ApiError>(body, JsonSerializerOptions.Web)!;
        (error.Code, error.Error).ShouldBe((ApiErrorCodes.NotFound, message));
        var headers = response.Headers.Concat(response.Content.Headers)
            .Where(h => !h.Key.Equals("Date", StringComparison.OrdinalIgnoreCase) && !h.Key.Contains("request-id", StringComparison.OrdinalIgnoreCase)
                && !h.Key.Equals("traceparent", StringComparison.OrdinalIgnoreCase))
            .OrderBy(h => h.Key, StringComparer.OrdinalIgnoreCase)
            .Select(h => $"{h.Key}: {string.Join(",", h.Value)}");
        return $"{string.Join("\n", headers)}\n\n{body}";
    }

    // Waits for a state, with a bound: the upload's link is given back (not spent) once the server has dealt with a request the client broke off.
    private async Task WaitUntilGivenBackAsync(string path)
    {
        using var limit = new CancellationTokenSource(Wait);
        await using var database = await OpenDatabaseAsync();
        while (await database.ExecuteScalarAsync<bool>("SELECT used_at IS NOT NULL FROM transfer_token WHERE token_hash = sha256(convert_to(@token, 'UTF8'))", new { token = TokenOf(path) }))
        {
            limit.Token.ThrowIfCancellationRequested();
            await Task.Yield();
        }
    }

    [Test]
    public async Task Download_WhenTheLinkIsLive_ShouldServeTheFileAsADownloadAndWorkAgain()
    {
        var project = await ProjectAsync();
        var (_, attachment) = await AssetAsync(project);
        var path = await DownloadLinkAsync(project, attachment);

        using var first = await Client.GetAsync(path);
        using var second = await Client.GetAsync(path);

        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await first.Content.ReadAsByteArrayAsync()).ShouldBe(Song);
        first.Content.Headers.ContentType!.MediaType.ShouldBe("audio/mpeg");
        first.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
        first.Content.Headers.ContentDisposition.FileName.ShouldBe("bed.mp3");
        first.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        first.Headers.CacheControl!.NoCache.ShouldBeTrue();
        second.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await second.Content.ReadAsByteArrayAsync()).ShouldBe(Song);
    }

    [Test]
    public async Task Download_WhenARangeIsAsked_ShouldServeThatPartAndCountNothing()
    {
        var project = await ProjectAsync();
        var (_, attachment) = await AssetAsync(project, kind: DemoAssetKind.Music);
        var path = await DownloadLinkAsync(project, attachment);
        using var ranged = new HttpRequestMessage(HttpMethod.Get, path);
        ranged.Headers.Range = new RangeHeaderValue(2, 4);

        using var part = await Client.SendAsync(ranged);
        using var whole = await Client.GetAsync(path);

        part.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
        (await part.Content.ReadAsByteArrayAsync()).ShouldBe(Song[2..5]);
        whole.StatusCode.ShouldBe(HttpStatusCode.OK);
        // The whole download is the control: it is counted, so a count of one means the ranged request was not.
        Usage.Events.Count(e => e.Name == UsageEventNames.ProjectDemoAssetDownloaded && e.ProjectId == project.Id).ShouldBe(1);
    }

    [Test]
    public async Task Download_WhenTheFileIsFetched_ShouldTrackTheAssetKindAndNothingTyped()
    {
        var project = await ProjectAsync();
        var (_, attachment) = await AssetAsync(project, name: "Secret title", kind: DemoAssetKind.Voice, fileName: "secret-file.mp3");
        var path = await DownloadLinkAsync(project, attachment);

        using var response = await Client.GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var tracked = await Usage.WaitForAsync(e => e.Name == UsageEventNames.ProjectDemoAssetDownloaded && e.ProjectId == project.Id, Wait);
        tracked.Properties.ShouldBe(new Dictionary<string, object> { [UsageProps.AssetKind] = "voice" });
        (tracked.Actor.UserId, tracked.Outcome, tracked.ProjectCount).ShouldBe((SeedIds.Users.Joel, UsageOutcome.Ok, 1));
        var text = JsonSerializer.Serialize(tracked, JsonSerializerOptions.Web);
        text.ShouldNotContain("Secret title");
        text.ShouldNotContain("secret-file");
        text.ShouldNotContain(path[(path.IndexOf("token=", StringComparison.Ordinal) + 6)..]);
    }

    [Test]
    public async Task Download_WhenTheLinkCannotBeUsed_ShouldAnswerOneNotFoundBody()
    {
        var project = await ProjectAsync();
        var (_, live) = await AssetAsync(project, "Live");
        var (_, removedId) = await AssetAsync(project, "Removed later");
        var (replacedAsset, replacedFile) = await AssetAsync(project, "Replaced later");
        var (_, memberFile) = await AssetAsync(project, "Member later");
        var uploadToken = await UploadLinkAsync(project, NewAsset("Wrong kind"));
        var removed = await DownloadLinkAsync(project, removedId);
        await SqlAsync("UPDATE demo_asset SET archived_at = now() WHERE attachment_id = @id", new { id = removedId });
        var replaced = await DownloadLinkAsync(project, replacedFile);
        using (var replace = await PutAsync(await UploadLinkAsync(project, new DemoAssetDraft(replacedAsset, new DemoAssetFields("Replaced later", DemoAssetKind.Music, null, null))), [1, 2, 3]))
        {
            replace.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var lostRole = await DownloadLinkAsync(project, memberFile, SeedIds.Users.Priya);
        await SqlAsync("UPDATE project_member SET archived_at = now() WHERE project_id = @project AND user_id = @user", new { project = project.Id, user = SeedIds.Users.Priya });
        var paths = new Dictionary<string, string>
        {
            ["unknown"] = "/api/downloads/demo-asset?token=not-a-token",
            ["none"] = "/api/downloads/demo-asset",
            ["expired"] = await DownloadLinkAsync(project, live, lifetime: TimeSpan.FromMinutes(-1)),
            ["removed asset"] = removed,
            ["replaced file"] = replaced,
            ["removed member"] = lostRole,
            ["upload token"] = uploadToken.Replace("/uploads/", "/downloads/", StringComparison.Ordinal),
        };

        var bodies = new Dictionary<string, string>();
        foreach (var (label, path) in paths)
        {
            using var response = await Client.GetAsync(path);
            bodies[label] = await BodyOfAsync(response, "That download link is not valid.");
        }

        bodies.Values.Distinct().Count().ShouldBe(1, string.Join(", ", bodies.Keys));
        using var control = await Client.GetAsync(await DownloadLinkAsync(project, live));
        control.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Download_WhenAnAdminBecameAMember_ShouldStillServe()
    {
        var project = await ProjectAsync();
        var (_, attachment) = await AssetAsync(project);
        var path = await DownloadLinkAsync(project, attachment);
        await SqlAsync("UPDATE project_member SET role = 'member' WHERE project_id = @project AND user_id = @user", new { project = project.Id, user = SeedIds.Users.Joel });

        using var response = await Client.GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Upload_WhenAddingAnAsset_ShouldSaveTheDraftAsTheUserAndAnswerWhatWasSaved()
    {
        var project = await ProjectAsync();
        var path = await UploadLinkAsync(project, NewAsset("  Fresh bed  ", "  Under a voice. ", null), "fresh.mp3", "audio/mpeg");

        using var response = await PutAsync(path, Song);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<UploadedBody>(JsonSerializerOptions.Web)).ShouldBe(new UploadedBody("Fresh bed", "music", "fresh.mp3", Song.Length, false));
        var saved = (await FilesAsync(project)).Single();
        (saved.Name, saved.Kind, saved.WhenToUse, saved.Source, saved.FileName, saved.ContentType, saved.SizeBytes).ShouldBe(("Fresh bed", DemoAssetKind.Music, "Under a voice.", null, "fresh.mp3", "audio/mpeg", Song.Length));
        (await BytesOfAsync(project, saved.AttachmentId)).ShouldBe(Song);
        await using var database = await OpenDatabaseAsync();
        var row = await database.QuerySingleAsync<(string AgentName, string Via, Guid UploadedBy, Guid CreatedBy)>(
            "SELECT a.agent_name AS AgentName, a.uploaded_via AS Via, a.uploaded_by AS UploadedBy, d.created_by AS CreatedBy FROM attachment a JOIN demo_asset d ON d.attachment_id = a.id WHERE a.id = @id",
            new { id = saved.AttachmentId });
        row.ShouldBe((Agent, "save_demo_asset", SeedIds.Users.Joel, SeedIds.Users.Joel));
    }

    [Test]
    public async Task Upload_WhenNoContentTypeIsKnown_ShouldStoreTheTypeTheExtensionStandsFor()
    {
        var project = await ProjectAsync();
        var path = await UploadLinkAsync(project, NewAsset(), "fresh.mp3", "application/octet-stream");

        using var response = await PutAsync(path, Song);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await FilesAsync(project)).Single().ContentType.ShouldBe("audio/mpeg");
    }

    [Test]
    public async Task Upload_WhenReplacingAFile_ShouldKeepTheAssetSwapTheFileAndApplyTheFields()
    {
        var project = await ProjectAsync();
        var (assetId, oldFile) = await AssetAsync(project);
        var path = await UploadLinkAsync(project, new DemoAssetDraft(assetId, new DemoAssetFields("Bed", DemoAssetKind.Music, null, "Bought")), "newer.mp3");

        using var response = await PutAsync(path, [7, 7, 7]);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<UploadedBody>(JsonSerializerOptions.Web)).ShouldBe(new UploadedBody("Bed", "music", "newer.mp3", 3, true));
        var saved = (await FilesAsync(project)).Single();
        (saved.AssetId, saved.WhenToUse, saved.Source).ShouldBe((assetId, null, "Bought"));
        saved.AttachmentId.ShouldNotBe(oldFile);
        (await BytesOfAsync(project, saved.AttachmentId)).ShouldBe([7, 7, 7]);
    }

    [Test]
    public async Task Upload_WhenUsedTwice_ShouldSaveOnceAndRefuseTheSecond()
    {
        var project = await ProjectAsync();
        var path = await UploadLinkAsync(project, NewAsset());
        (await PutAsync(path, Song)).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var again = await PutAsync(path, [9, 9]);

        await BodyOfAsync(again, "That upload link is not valid.");
        (await FilesAsync(project)).Count.ShouldBe(1);
        (await AttachmentCountAsync(project)).ShouldBe(1);
    }

    [Test]
    public async Task Upload_WhenTwoPutsRaceOnOneLink_ShouldSaveOneAndRefuseTheOther()
    {
        var project = await ProjectAsync();
        var path = await UploadLinkAsync(project, NewAsset());

        var statuses = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            using var response = await PutAsync(path, new byte[1024]);
            return response.StatusCode;
        }));

        statuses.Order().ShouldBe([HttpStatusCode.OK, HttpStatusCode.NotFound]);
        (await AttachmentCountAsync(project)).ShouldBe(1);
    }

    [Test]
    public async Task Upload_WhenTheBodyIsOverTheLimitWithNoLength_ShouldRefuseOnFileSaveNothingAndAllowARetry()
    {
        var project = await ProjectAsync();
        var path = await UploadLinkAsync(project, NewAsset());

        using var tooBig = await PutChunkedAsync(path, new byte[Limit + 1]);

        var error = await ApiClient.ReadApiErrorAsync(tooBig, HttpStatusCode.BadRequest);
        (error.Code, error.Field, error.Error).ShouldBe((ApiErrorCodes.Validation, "file", "An asset can be at most 2 MB."));
        (await FilesAsync(project)).ShouldBeEmpty();
        (await AttachmentCountAsync(project)).ShouldBe(0);
        using var retry = await PutAsync(path, Song);
        retry.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await FilesAsync(project)).Count.ShouldBe(1);
    }

    [Test]
    public async Task Upload_WhenTheDeclaredLengthIsOverTheLimit_ShouldRefuseWithTheSameMessageAndAllowARetry()
    {
        var project = await ProjectAsync();
        var path = await UploadLinkAsync(project, NewAsset());

        using var tooBig = await PutAsync(path, new byte[Limit + 1]);

        var error = await ApiClient.ReadApiErrorAsync(tooBig, HttpStatusCode.BadRequest);
        (error.Code, error.Field, error.Error).ShouldBe((ApiErrorCodes.Validation, "file", "An asset can be at most 2 MB."));
        (await AttachmentCountAsync(project)).ShouldBe(0);
        using var retry = await PutAsync(path, Song);
        retry.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Upload_WhenTheNameWasTakenSinceTheLinkWasMade_ShouldRefuseAsAConflictAndAllowARetryOnceItIsFree()
    {
        var project = await ProjectAsync();
        var (rival, _) = await AssetAsync(project, "Fresh bed");
        var path = await UploadLinkAsync(project, NewAsset("Fresh bed"));

        using var refused = await PutAsync(path, Song);

        var error = await ApiClient.ReadApiErrorAsync(refused, HttpStatusCode.Conflict);
        (error.Code, error.Field).ShouldBe((ApiErrorCodes.Conflict, "name"));
        await SqlAsync("UPDATE demo_asset SET archived_at = now() WHERE id = @id", new { id = rival });
        using var retry = await PutAsync(path, Song);
        retry.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await FilesAsync(project)).Single().Name.ShouldBe("Fresh bed");
    }

    // The case that matters: the save committed and then the call failed, so the answer was lost. A retry of an edit would save a second file over the first,
    // and over whatever somebody changed since. The link must stay spent.
    [Test]
    public async Task Upload_WhenAnEditCommittedAndThenFailed_ShouldNotLetTheLinkSaveAgain()
    {
        var project = await ProjectAsync();
        var (assetId, _) = await AssetAsync(project);
        var path = await UploadLinkAsync(project, new DemoAssetDraft(assetId, new DemoAssetFields("Bed", DemoAssetKind.Music, "Changed.", null)), "first.mp3");
        _fault.FailNextSaveAfterCommit();

        using var lost = await PutAsync(path, [1, 1, 1]);
        using var retry = await PutAsync(path, [2, 2, 2]);

        lost.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        await BodyOfAsync(retry, "That upload link is not valid.");
        var saved = (await FilesAsync(project)).Single();
        (saved.FileName, saved.WhenToUse).ShouldBe(("first.mp3", "Changed."));
        (await BytesOfAsync(project, saved.AttachmentId)).ShouldBe([1, 1, 1]);
        (await AttachmentCountAsync(project)).ShouldBe(2);
    }

    [Test]
    public async Task Upload_WhenAnAddCommittedAndThenFailed_ShouldNotLetTheLinkSaveAgain()
    {
        var project = await ProjectAsync();
        var path = await UploadLinkAsync(project, NewAsset("Fresh bed"));
        _fault.FailNextSaveAfterCommit();

        using var lost = await PutAsync(path, [1, 1, 1]);
        using var retry = await PutAsync(path, [2, 2, 2]);

        lost.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        await BodyOfAsync(retry, "That upload link is not valid.");
        (await FilesAsync(project)).Count.ShouldBe(1);
        (await AttachmentCountAsync(project)).ShouldBe(1);
    }

    // A database failure before the commit looks the same from outside as one during it, so the link stays spent and the agent asks for a new one.
    [Test]
    public async Task Upload_WhenTheDatabaseFailedBeforeTheCommit_ShouldKeepTheLinkSpent()
    {
        var project = await ProjectAsync();
        var path = await UploadLinkAsync(project, NewAsset("Fresh bed"));
        _fault.FailNextSaveWithDatabaseErrorBeforeCommit();

        using var failed = await PutAsync(path, [1, 1, 1]);
        using var retry = await PutAsync(path, [2, 2, 2]);

        failed.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        await BodyOfAsync(retry, "That upload link is not valid.");
        (await FilesAsync(project)).ShouldBeEmpty();
    }

    [Test]
    public async Task Upload_WhenTheBlobStoreFailed_ShouldGiveTheLinkBack()
    {
        var project = await ProjectAsync();
        var path = await UploadLinkAsync(project, NewAsset("Fresh bed"));
        _fault.FailNextBlobPut();

        using var failed = await PutAsync(path, [1, 1, 1]);
        using var retry = await PutAsync(path, [2, 2, 2]);

        failed.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        retry.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await FilesAsync(project)).Count.ShouldBe(1);
    }

    [Test]
    public async Task Upload_WhenTheBodyBreaksOff_ShouldGiveTheLinkBack()
    {
        var project = await ProjectAsync();
        var path = await UploadLinkAsync(project, NewAsset("Fresh bed"));

        await Should.ThrowAsync<HttpRequestException>(() => Client.PutAsync(path, new BreaksOffContent(_fault.PutEntered, Wait)));
        _fault.PutEntered.IsCompleted.ShouldBeTrue();
        await WaitUntilGivenBackAsync(path);
        using var retry = await PutAsync(path, Song);

        retry.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await FilesAsync(project)).Count.ShouldBe(1);
        (await AttachmentCountAsync(project)).ShouldBe(1);
    }

    // Someone else replaced the file since the link was made. That is not a sign that this save happened, so a refusal still gives the link back.
    [Test]
    public async Task Upload_WhenTooBigForAnAssetWhoseFileSomeoneElseReplaced_ShouldGiveTheLinkBack()
    {
        var project = await ProjectAsync();
        var (assetId, _) = await AssetAsync(project);
        var draft = new DemoAssetDraft(assetId, new DemoAssetFields("Bed", DemoAssetKind.Music, null, null));
        var path = await UploadLinkAsync(project, draft, "mine.mp3");
        using (var other = await PutAsync(await UploadLinkAsync(project, draft, "theirs.mp3"), [4, 4]))
        {
            other.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var tooBig = await PutChunkedAsync(path, new byte[Limit + 1]);
        using var retry = await PutAsync(path, [5, 5, 5]);

        (await ApiClient.ReadApiErrorAsync(tooBig, HttpStatusCode.BadRequest)).Field.ShouldBe("file");
        retry.StatusCode.ShouldBe(HttpStatusCode.OK);
        var saved = (await FilesAsync(project)).Single();
        saved.FileName.ShouldBe("mine.mp3");
        (await BytesOfAsync(project, saved.AttachmentId)).ShouldBe([5, 5, 5]);
    }

    [Test]
    public async Task Upload_WhenAnAssetWasRemovedAndTheLengthIsOverTheLimit_ShouldAnswerTheCommonNotFound()
    {
        var project = await ProjectAsync();
        var (assetId, _) = await AssetAsync(project);
        var path = await UploadLinkAsync(project, new DemoAssetDraft(assetId, new DemoAssetFields("Bed", DemoAssetKind.Music, null, null)));
        await SqlAsync("UPDATE demo_asset SET archived_at = now() WHERE id = @id", new { id = assetId });

        using var response = await PutAsync(path, new byte[Limit + 1]);

        (await BodyOfAsync(response, "That upload link is not valid.")).ShouldContain("not_found");
    }

    [Test]
    public async Task Upload_WhenAnEditLeftFieldsOutAndTheAssetChangedSince_ShouldKeepWhatChangedAndApplyWhatWasGiven()
    {
        var project = await ProjectAsync();
        var (assetId, _) = await AssetAsync(project);
        var made = new DemoAssetFields("Bed", DemoAssetKind.Music, "Under a voice.", "Own work");
        var path = await UploadLinkAsync(project, new DemoAssetDraft(assetId, made with { Source = "Bought" }, DemoAssetDraft.Left.Name | DemoAssetDraft.Left.Kind | DemoAssetDraft.Left.WhenToUse));
        await SqlAsync("UPDATE demo_asset SET name = 'Renamed', kind = 'logo', when_to_use = NULL WHERE id = @id", new { id = assetId });

        using var response = await PutAsync(path, [3, 3]);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var saved = (await FilesAsync(project)).Single();
        (saved.Name, saved.Kind, saved.WhenToUse, saved.Source).ShouldBe(("Renamed", DemoAssetKind.Logo, null, "Bought"));
    }

    [Test]
    public async Task Upload_WhenTheLinkNamesEveryField_ShouldSaveThoseAndNotTheLiveOnes()
    {
        var project = await ProjectAsync();
        var (assetId, _) = await AssetAsync(project);
        var path = await UploadLinkAsync(project, new DemoAssetDraft(assetId, new DemoAssetFields("Chosen", DemoAssetKind.Voice, null, "Given")));
        await SqlAsync("UPDATE demo_asset SET name = 'Renamed' WHERE id = @id", new { id = assetId });

        using var response = await PutAsync(path, [3, 3]);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var saved = (await FilesAsync(project)).Single();
        (saved.Name, saved.Kind, saved.WhenToUse, saved.Source).ShouldBe(("Chosen", DemoAssetKind.Voice, null, "Given"));
    }

    [Test]
    public async Task Upload_WhenTheSaveFailedBeforeCommitting_ShouldGiveTheLinkBack()
    {
        var project = await ProjectAsync();
        var (assetId, original) = await AssetAsync(project);
        var path = await UploadLinkAsync(project, new DemoAssetDraft(assetId, new DemoAssetFields("Bed", DemoAssetKind.Music, null, null)), "first.mp3");
        _fault.FailNextSaveBeforeCommit();

        using var failed = await PutAsync(path, [1, 1, 1]);
        (await FilesAsync(project)).Single().AttachmentId.ShouldBe(original);
        using var retry = await PutAsync(path, [2, 2, 2]);

        failed.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        retry.StatusCode.ShouldBe(HttpStatusCode.OK);
        var saved = (await FilesAsync(project)).Single();
        (await BytesOfAsync(project, saved.AttachmentId)).ShouldBe([2, 2, 2]);
    }

    [Test]
    public async Task Upload_WhenTheLinkCannotBeUsed_ShouldAnswerOneNotFoundBodyAndSaveNothing()
    {
        var project = await ProjectAsync();
        var (gone, _) = await AssetAsync(project, "Gone");
        var spent = await UploadLinkAsync(project, NewAsset("Spent"));
        (await PutAsync(spent, Song)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var removedAsset = await UploadLinkAsync(project, new DemoAssetDraft(gone, new DemoAssetFields("Gone", DemoAssetKind.Music, null, null)));
        await SqlAsync("UPDATE demo_asset SET archived_at = now() WHERE id = @id", new { id = gone });
        var asMember = await ProjectAsync();
        var memberLink = await UploadLinkAsync(asMember, NewAsset("As member"));
        await SqlAsync("UPDATE project_member SET role = 'member' WHERE project_id = @project AND user_id = @user", new { project = asMember.Id, user = SeedIds.Users.Joel });
        var removedMember = await ProjectAsync();
        var removedLink = await UploadLinkAsync(removedMember, NewAsset("Removed member"));
        await SqlAsync("UPDATE project_member SET archived_at = now() WHERE project_id = @project AND user_id = @user", new { project = removedMember.Id, user = SeedIds.Users.Joel });
        var (_, attachment) = await AssetAsync(project, "For download");
        var paths = new Dictionary<string, string>
        {
            ["unknown"] = "/api/uploads/demo-asset?token=not-a-token",
            ["none"] = "/api/uploads/demo-asset",
            ["expired"] = await UploadLinkAsync(project, NewAsset("Expired"), lifetime: TimeSpan.FromMinutes(-1)),
            ["spent"] = spent,
            ["removed asset"] = removedAsset,
            ["admin became a member"] = memberLink,
            ["removed member"] = removedLink,
            ["download token"] = (await DownloadLinkAsync(project, attachment)).Replace("/downloads/", "/uploads/", StringComparison.Ordinal),
        };

        var bodies = new Dictionary<string, string>();
        foreach (var (label, path) in paths)
        {
            using var response = await PutAsync(path, Song);
            bodies[label] = await BodyOfAsync(response, "That upload link is not valid.");
        }

        bodies.Values.Distinct().Count().ShouldBe(1, string.Join(", ", bodies.Keys));
        (await FilesAsync(project)).Select(f => f.Name).Order().ShouldBe(["For download", "Spent"]);
        (await FilesAsync(asMember)).ShouldBeEmpty();
        (await FilesAsync(removedMember)).ShouldBeEmpty();
    }

    [Test]
    public async Task Links_ShouldKeepTokensOutOfEveryLogLine()
    {
        var project = await ProjectAsync();
        var (_, attachment) = await AssetAsync(project);
        var download = await DownloadLinkAsync(project, attachment);
        var upload = await UploadLinkAsync(project, NewAsset());
        var tooBig = await UploadLinkAsync(project, NewAsset("Too big"));
        var tokens = new[] { download, upload, tooBig }.Select(TokenOf).ToList();

        (await Client.GetAsync(download)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await PutAsync(upload, Song)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await PutAsync(tooBig, new byte[Limit + 1])).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await PutAsync(upload, Song)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Client.GetAsync("/api/downloads/demo-asset?token=not-a-token")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // The control: the framework's own request line (information level, which the app's settings keep out of the log) holds the token, so the capture can see one.
        _logs.Lines.ShouldContain(line => line.Contains(tokens[0], StringComparison.Ordinal));
        var logged = _logs.Lines.Where(line => !Quiet(line)).ToList();
        logged.Count.ShouldBeGreaterThan(0);
        foreach (var token in tokens)
        {
            logged.ShouldNotContain(line => line.Contains(token, StringComparison.Ordinal));
        }
    }

    private static string TokenOf(string path) => path[(path.IndexOf("token=", StringComparison.Ordinal) + 6)..];

    // What appsettings.json keeps out of the log: Microsoft.AspNetCore below warning.
    private static bool Quiet(string line)
        => line.Contains(" Microsoft.AspNetCore", StringComparison.Ordinal)
            && (line.StartsWith("Trace ", StringComparison.Ordinal) || line.StartsWith("Debug ", StringComparison.Ordinal) || line.StartsWith("Information ", StringComparison.Ordinal));

    private sealed record UploadedBody(string Name, string Kind, string FileName, long SizeBytes, bool Replaced);

    // What the next save does, once: set by a test, taken by the writes or the blob store.
    private sealed class SaveThenFail
    {
        private int _mode;

        private TaskCompletionSource _putEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);

        // Completes when a blob put has been entered, which happens after the link was claimed.
        public Task PutEntered => _putEntered.Task;

        public void NotePutEntered() => _putEntered.TrySetResult();

        public void Reset()
        {
            Volatile.Write(ref _mode, 0);
            _putEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public void FailNextSaveAfterCommit() => Volatile.Write(ref _mode, 1);

        public void FailNextSaveBeforeCommit() => Volatile.Write(ref _mode, 2);

        public void FailNextSaveWithDatabaseErrorBeforeCommit() => Volatile.Write(ref _mode, 3);

        public void FailNextBlobPut() => Volatile.Write(ref _mode, 4);

        public bool Take(int mode) => Interlocked.CompareExchange(ref _mode, 0, mode) == mode;
    }

    // The real writes, with a failure that comes from outside them: a database error after a save committed (what a lost connection looks like), a database error before
    // it did, or another kind of failure before it did.
    private sealed class CommitThenFailWrites(IDemoAssetWrites inner, SaveThenFail fault) : IDemoAssetWrites
    {
        public Task<DemoAssetFields> CheckAsync(Guid projectId, Guid? assetId, DemoAssetFields fields, CancellationToken cancellationToken = default)
            => inner.CheckAsync(projectId, assetId, fields, cancellationToken);

        public async Task<Guid> AddAsync(Guid projectId, DemoAssetFields fields, DemoAssetUpload file, AttachmentSource? source = null, CancellationToken cancellationToken = default)
        {
            Before();
            var id = await inner.AddAsync(projectId, fields, file, source, cancellationToken);
            After();
            return id;
        }

        public async Task EditAsync(Guid projectId, Guid assetId, DemoAssetFields fields, DemoAssetUpload? file, AttachmentSource? source = null, CancellationToken cancellationToken = default)
        {
            Before();
            await inner.EditAsync(projectId, assetId, fields, file, source, cancellationToken);
            After();
        }

        public Task RemoveAsync(Guid projectId, Guid assetId, CancellationToken cancellationToken = default) => inner.RemoveAsync(projectId, assetId, cancellationToken);

        public Task RestoreAsync(Guid projectId, Guid assetId, CancellationToken cancellationToken = default) => inner.RestoreAsync(projectId, assetId, cancellationToken);

        private void Before()
        {
            if (fault.Take(2))
            {
                throw new IOException("The save failed before the commit.");
            }

            if (fault.Take(3))
            {
                throw new NpgsqlException("The database failed before the commit.");
            }
        }

        private void After()
        {
            if (fault.Take(1))
            {
                throw new NpgsqlException("The connection dropped as the save committed.");
            }
        }
    }

    // A blob store whose next put fails, as a full disk or a lost bucket would.
    private sealed class FailingBlobStore(IBlobStore inner, SaveThenFail fault) : IBlobStore
    {
        public Task<long> PutAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
        {
            fault.NotePutEntered();
            return PutOnceAsync(key, content, contentType, cancellationToken);
        }

        private Task<long> PutOnceAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
            => fault.Take(4) ? throw new IOException("The blob store failed.") : inner.PutAsync(key, content, contentType, cancellationToken);

        public Task<BlobContent?> GetAsync(string key, CancellationToken cancellationToken) => inner.GetAsync(key, cancellationToken);

        public Task<Stream?> OpenAtAsync(string key, long offset, CancellationToken cancellationToken) => inner.OpenAtAsync(key, offset, cancellationToken);

        public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken) => inner.ExistsAsync(key, cancellationToken);

        public Task DeleteAsync(string key, CancellationToken cancellationToken) => inner.DeleteAsync(key, cancellationToken);
    }

    // A request that sends some bytes and then breaks off, as a dropped connection does.
    // It breaks off only once the server has claimed the link and started storing (entered), so a give-back is what the test waits for.
    private sealed class BreaksOffContent(Task entered, TimeSpan bound) : HttpContent
    {
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            await stream.WriteAsync(new byte[100]);
            await stream.FlushAsync();
            using var limit = new CancellationTokenSource();
            await Task.WhenAny(entered, Task.Delay(bound, limit.Token));
            await limit.CancelAsync();
            throw new IOException("The client broke off.");
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
