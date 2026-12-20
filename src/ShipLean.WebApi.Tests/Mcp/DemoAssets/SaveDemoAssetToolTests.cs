using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Mcp.DemoAssets;

// save_demo_asset over /mcp as an agent working for a project admin. Adding saves nothing: it hands out a link for the file, and the link carries what the admin asked for
// at that moment. A change with no file is saved at once. A project of its own for each test.
[TestFixture]
public class SaveDemoAssetToolTests : DemoAssetToolFixture
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private async Task<ProjectTransferGrant> GrantOfAsync(JsonElement result)
    {
        var token = Uri.UnescapeDataString(new Uri(result.GetProperty("upload_url").GetString()!).Query["?token=".Length..]);
        using var scope = Host.Services.CreateScope();
        var grant = await scope.ServiceProvider.GetRequiredService<IProjectTransferTokens>().FindAsync(ProjectTransferKind.DemoAssetUpload, token);
        return grant.ShouldNotBeNull();
    }

    private async Task<int> LinkCountAsync(ArrangedProject project)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM transfer_token WHERE project_id = @id", new { id = project.Id });
    }

    [Test]
    public async Task SaveDemoAsset_WhenAddingWithAFileName_ShouldReturnAnUploadLinkAndSaveNothing()
    {
        var project = await ProjectAsync();
        var now = Host.Services.GetRequiredService<TimeProvider>().GetUtcNow();

        var reply = await CallAsync("save_demo_asset", project, """{"name":"  Calm bed ","kind":"music","when_to_use":"Under a voice. ","source":"Own work","file_name":"bed.mp3","content_type":"audio/mpeg"}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var result = reply.Structured();
        result.GetProperty("saved").GetBoolean().ShouldBeFalse();
        var url = result.GetProperty("upload_url").GetString()!;
        new Uri(url).AbsolutePath.ShouldBe("/api/uploads/demo-asset");
        result.GetProperty("command").GetString().ShouldBe($"curl -T <file> '{url}'");
        result.GetProperty("expires_at").GetDateTimeOffset().ShouldBeInRange(now.AddMinutes(9), now.AddMinutes(11));
        reply.ResultText().ShouldContain("Nothing is saved yet");
        var grant = await GrantOfAsync(result);
        grant.Draft.ShouldBe(new DemoAssetDraft(null, new DemoAssetFields("Calm bed", DemoAssetKind.Music, "Under a voice.", "Own work")));
        (grant.ProjectId, grant.Name, grant.ContentType, grant.UserId).ShouldBe((project.Id, "bed.mp3", "audio/mpeg", SeedIds.Users.Joel));
        (await FilesAsync(project)).ShouldBeEmpty();
        (await AttachmentCountAsync(project)).ShouldBe(0);
    }

    [Test]
    public async Task SaveDemoAsset_WhenNoContentTypeIsGiven_ShouldPutOctetStreamInTheLink()
    {
        var project = await ProjectAsync();

        var grant = await GrantOfAsync(await OkAsync("save_demo_asset", project, """{"name":"Bed","kind":"music","file_name":"bed.mp3"}"""));

        grant.ContentType.ShouldBe("application/octet-stream");
    }

    [Test]
    public async Task SaveDemoAsset_WhenEditingWithoutAFile_ShouldSaveAtOnceAndKeepWhatWasLeftOut()
    {
        var project = await ProjectAsync();
        var (assetId, attachmentId) = await ArrangeAsync(project, a => a.WithName("Bed").OfKind(DemoAssetKind.Music).WithNote("Old note.").WithSource("Own work").WithFile("bed.mp3", "audio/mpeg", [1, 2]));

        var reply = await CallAsync("save_demo_asset", project, """{"asset":"bed","when_to_use":"New note."}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var result = reply.Structured();
        result.GetProperty("saved").GetBoolean().ShouldBeTrue();
        result.GetProperty("upload_url").ValueKind.ShouldBe(JsonValueKind.Null);
        result.GetProperty("command").ValueKind.ShouldBe(JsonValueKind.Null);
        var saved = (await FilesAsync(project)).Single();
        (saved.AssetId, saved.AttachmentId, saved.Name, saved.Kind, saved.WhenToUse, saved.Source, saved.FileName).ShouldBe((assetId, attachmentId, "Bed", DemoAssetKind.Music, "New note.", "Own work", "bed.mp3"));
        (await LinkCountAsync(project)).ShouldBe(0);
    }

    [Test]
    public async Task SaveDemoAsset_WhenEditingWithoutAFileAndGivingEveryField_ShouldChangeThemAll()
    {
        var project = await ProjectAsync();
        await ArrangeAsync(project, a => a.WithName("Bed").OfKind(DemoAssetKind.Music).WithNote("Old.").WithSource("Old source"));

        await OkAsync("save_demo_asset", project, """{"asset":"Bed","name":"Mark","kind":"logo","when_to_use":"New.","source":"New source"}""");

        var saved = (await FilesAsync(project)).Single();
        (saved.Name, saved.Kind, saved.WhenToUse, saved.Source).ShouldBe(("Mark", DemoAssetKind.Logo, "New.", "New source"));
    }

    [Test]
    public async Task SaveDemoAsset_WhenEditingWithAnEmptyNoteAndNoFile_ShouldClearTheNoteAndKeepTheSource()
    {
        var project = await ProjectAsync();
        await ArrangeAsync(project, a => a.WithName("Bed").OfKind(DemoAssetKind.Music).WithNote("Old note.").WithSource("Own work"));

        await OkAsync("save_demo_asset", project, """{"asset":"Bed","when_to_use":""}""");

        var saved = (await FilesAsync(project)).Single();
        (saved.WhenToUse, saved.Source).ShouldBe((null, "Own work"));
    }

    [Test]
    public async Task SaveDemoAsset_WhenEditingWithAFile_ShouldSaveNothingAndCarryTheMergedFields()
    {
        var project = await ProjectAsync();
        var (assetId, attachmentId) = await ArrangeAsync(project, a => a.WithName("Bed").OfKind(DemoAssetKind.Music).WithNote("Old note.").WithSource("Own work"));

        var result = await OkAsync("save_demo_asset", project, """{"asset":"Bed","source":"Bought","file_name":"new.mp3"}""");

        result.GetProperty("saved").GetBoolean().ShouldBeFalse();
        (await GrantOfAsync(result)).Draft.ShouldBe(new DemoAssetDraft(assetId, new DemoAssetFields("Bed", DemoAssetKind.Music, "Old note.", "Bought"), DemoAssetDraft.Left.Name | DemoAssetDraft.Left.Kind | DemoAssetDraft.Left.WhenToUse));
        var unchanged = (await FilesAsync(project)).Single();
        (unchanged.AttachmentId, unchanged.Source).ShouldBe((attachmentId, "Own work"));
    }

    [Test]
    public async Task SaveDemoAsset_WhenEditingWithAFileAndAnEmptyNote_ShouldCarryNoNote()
    {
        var project = await ProjectAsync();
        var (assetId, _) = await ArrangeAsync(project, a => a.WithName("Bed").OfKind(DemoAssetKind.Music).WithNote("Old note.").WithSource("Own work"));

        var result = await OkAsync("save_demo_asset", project, """{"asset":"Bed","when_to_use":"","file_name":"new.mp3"}""");

        (await GrantOfAsync(result)).Draft.ShouldBe(new DemoAssetDraft(assetId, new DemoAssetFields("Bed", DemoAssetKind.Music, null, "Own work"), DemoAssetDraft.Left.Name | DemoAssetDraft.Left.Kind | DemoAssetDraft.Left.Source));
        (await FilesAsync(project)).Single().WhenToUse.ShouldBe("Old note.");
    }

    private async Task<string> PutAsync(JsonElement result, byte[] bytes)
    {
        var uri = new Uri(result.GetProperty("upload_url").GetString()!);
        using var response = await Client.PutAsync(uri.PathAndQuery, new ByteArrayContent(bytes));
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadAsStringAsync();
    }

    // The link was made with only a new file and a source. The note and the name were changed on the page since: the upload keeps them.
    [Test]
    public async Task SaveDemoAsset_WhenTheAssetChangesBeforeTheFileArrives_ShouldKeepWhatWasLeftOutAsItIsNow()
    {
        var project = await ProjectAsync();
        var (assetId, _) = await ArrangeAsync(project, a => a.WithName("Bed").OfKind(DemoAssetKind.Music).WithNote("Old note.").WithSource("Own work"));
        var result = await OkAsync("save_demo_asset", project, """{"asset":"Bed","source":"Bought","file_name":"new.mp3"}""");
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync("UPDATE demo_asset SET name = 'Renamed', when_to_use = 'Changed on the page.', kind = 'logo' WHERE id = @assetId", new { assetId });
        }

        await PutAsync(result, [1, 2, 3]);

        var saved = (await FilesAsync(project)).Single();
        (saved.AssetId, saved.Name, saved.Kind, saved.WhenToUse, saved.Source, saved.FileName).ShouldBe((assetId, "Renamed", DemoAssetKind.Logo, "Changed on the page.", "Bought", "new.mp3"));
    }

    [Test]
    public async Task SaveDemoAsset_WhenTheNoteWasClearedInTheCall_ShouldStayClearedWhateverItBecameOnThePage()
    {
        var project = await ProjectAsync();
        var (assetId, _) = await ArrangeAsync(project, a => a.WithName("Bed").OfKind(DemoAssetKind.Music).WithNote("Old note.").WithSource("Own work"));
        var result = await OkAsync("save_demo_asset", project, """{"asset":"Bed","when_to_use":"","file_name":"new.mp3"}""");
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync("UPDATE demo_asset SET when_to_use = 'Written again.', name = 'Renamed' WHERE id = @assetId", new { assetId });
        }

        await PutAsync(result, [1, 2, 3]);

        var saved = (await FilesAsync(project)).Single();
        (saved.Name, saved.WhenToUse, saved.Source).ShouldBe(("Renamed", null, "Own work"));
    }

    [Test]
    public async Task SaveDemoAsset_WhenThereIsNothingToChange_ShouldSucceedAndLeaveTheFieldsAsTheyAre()
    {
        var project = await ProjectAsync();
        await ArrangeAsync(project, a => a.WithName("Bed").OfKind(DemoAssetKind.Music).WithNote("Old note.").WithSource("Own work"));
        var before = (await FilesAsync(project)).Single();

        var result = await OkAsync("save_demo_asset", project, """{"asset":"Bed"}""");

        result.GetProperty("saved").GetBoolean().ShouldBeTrue();
        (await FilesAsync(project)).Single().ShouldBe(before);
    }

    [TestCase("dir/")]
    [TestCase("folder\\")]
    [TestCase("a\u202Eb.mp3")]
    [TestCase("   ")]
    public async Task SaveDemoAsset_WhenTheUploadWouldRefuseTheFileName_ShouldRefuseOnFileNameAndIssueNoLink(string fileName)
    {
        var project = await ProjectAsync();

        var refusal = Error(await CallAsync("save_demo_asset", project, JsonSerializer.Serialize(new { name = "Bed", kind = "music", file_name = fileName })));

        (refusal.Code, refusal.Field).ShouldBe((ApiErrorCodes.Validation, "file_name"));
        (await LinkCountAsync(project)).ShouldBe(0);
    }

    [Test]
    public async Task SaveDemoAsset_WhenTheFileNameHasADirectory_ShouldCarryTheCleanedName()
    {
        var project = await ProjectAsync();

        var result = await OkAsync("save_demo_asset", project, """{"name":"Bed","kind":"music","file_name":" music/bed.mp3 "}""");

        result.GetProperty("file_name").GetString().ShouldBe("bed.mp3");
        (await GrantOfAsync(result)).Name.ShouldBe("bed.mp3");
    }

    [Test]
    public async Task SaveDemoAsset_WhenTheNameIsInUseByAnotherAsset_ShouldRefuseAtOnceAndIssueNoLink()
    {
        var project = await ProjectAsync();
        await ArrangeAsync(project, a => a.WithName("Bed").OfKind(DemoAssetKind.Music));
        await ArrangeAsync(project, a => a.WithName("Mark").OfKind(DemoAssetKind.Logo));

        var added = Error(await CallAsync("save_demo_asset", project, """{"name":"BED","kind":"music","file_name":"x.mp3"}"""));
        var renamed = Error(await CallAsync("save_demo_asset", project, """{"asset":"Mark","name":"bed"}"""));

        (added.Code, added.Field).ShouldBe((ApiErrorCodes.Conflict, "name"));
        (renamed.Code, renamed.Field).ShouldBe((ApiErrorCodes.Conflict, "name"));
        added.Message.ShouldContain("already has an asset with that name");
        (await LinkCountAsync(project)).ShouldBe(0);
    }

    [Test]
    public async Task SaveDemoAsset_WhenEditingAnAssetThatIsNotThere_ShouldAnswerNotFoundOnAssetWithTheLiveNames()
    {
        var project = await ProjectAsync();
        await ArrangeAsync(project, a => a.WithName("Bed").OfKind(DemoAssetKind.Music));
        await ArrangeAsync(project, a => a.WithName("Mark").OfKind(DemoAssetKind.Logo));
        await ArrangeAsync(project, a => a.WithName("Gone").OfKind(DemoAssetKind.Logo).Removed());

        var reply = await CallAsync("save_demo_asset", project, """{"asset":"Gone","name":"Back"}""");

        var (code, field, _) = Error(reply);
        (code, field).ShouldBe((ApiErrorCodes.NotFound, "asset"));
        reply.Structured().GetProperty("error").GetProperty("candidates").EnumerateArray().Select(c => c.GetString()).Order().ShouldBe(["Bed", "Mark"]);
    }

    [Test]
    public async Task SaveDemoAsset_WhenAMemberAsks_ShouldRefuseAndChangeNothing()
    {
        var project = await ProjectAsync();
        await ArrangeAsync(project, a => a.WithName("Bed").OfKind(DemoAssetKind.Music).WithNote("Old."));

        var edit = Error(await CallAsync("save_demo_asset", project, """{"asset":"Bed","when_to_use":"Hacked."}""", TestUser.Priya));
        var add = Error(await CallAsync("save_demo_asset", project, """{"name":"New","kind":"music","file_name":"n.mp3"}""", TestUser.Priya));

        edit.Code.ShouldBe(ApiErrorCodes.Forbidden);
        add.Code.ShouldBe(ApiErrorCodes.Forbidden);
        (await FilesAsync(project)).Single().WhenToUse.ShouldBe("Old.");
        (await LinkCountAsync(project)).ShouldBe(0);
    }

    [Test]
    public async Task SaveDemoAsset_WhenTheCallerIsNotInTheProject_ShouldAnswerAsForAProjectThatDoesNotExist()
    {
        var project = await ProjectAsync();

        var (code, _, message) = Error(await CallAsync("save_demo_asset", project, """{"name":"New","kind":"music","file_name":"n.mp3"}""", TestUser.Tom));
        var (unknownCode, _, unknownMessage) = Error(await CallAsync("save_demo_asset", null, """{"project":"ZZZZ","name":"New","kind":"music","file_name":"n.mp3"}""", TestUser.Tom));

        (code, message).ShouldBe((unknownCode, unknownMessage));
        (await LinkCountAsync(project)).ShouldBe(0);
    }

    [TestCase("""{"kind":"music","file_name":"a.mp3"}""", "name")]
    [TestCase("""{"name":"A","file_name":"a.mp3"}""", "kind")]
    [TestCase("""{"name":"A","kind":"music"}""", "file_name")]
    [TestCase("""{"name":"A","kind":"jingle","file_name":"a.mp3"}""", "kind")]
    [TestCase("""{"name":"A","kind":"music","file_name":"a\u0007.mp3"}""", "file_name")]
    [TestCase("""{"name":"A","kind":"music","file_name":"a.mp3","content_type":"not a type"}""", "content_type")]
    public async Task SaveDemoAsset_WhenAddingWithAMissingOrBadArgument_ShouldRefuseOnThatArgument(string arguments, string field)
    {
        var project = await ProjectAsync();

        var refusal = Error(await CallAsync("save_demo_asset", project, arguments));

        (refusal.Code, refusal.Field).ShouldBe((ApiErrorCodes.Validation, field));
        (await LinkCountAsync(project)).ShouldBe(0);
    }

    [Test]
    public async Task SaveDemoAsset_WhenAFieldBreaksTheAssetRules_ShouldRefuseWithTheStoresMessage()
    {
        var project = await ProjectAsync();

        var refusal = Error(await CallAsync("save_demo_asset", project, $$"""{"name":"A","kind":"music","file_name":"a.mp3","when_to_use":"{{new string('x', 501)}}"}"""));

        (refusal.Code, refusal.Field, refusal.Message).ShouldBe((ApiErrorCodes.Validation, "whenToUse", "When to use it can be at most 500 characters."));
    }

    [Test]
    public async Task SaveDemoAsset_WhenTheFileNameHoldsShellText_ShouldShowItInTheResultAndKeepItOutOfTheCommand()
    {
        const string hostile = "a';rm -rf x.mp3";
        var project = await ProjectAsync();

        var result = await OkAsync("save_demo_asset", project, $$"""{"name":"Hostile '; rm -rf ~","kind":"music","file_name":"{{hostile}}"}""");

        result.GetProperty("file_name").GetString().ShouldBe(hostile);
        var command = result.GetProperty("command").GetString()!;
        command.ShouldNotContain("rm -rf");
        command.ShouldNotContain("a';");
        command.ShouldBe($"curl -T <file> '{result.GetProperty("upload_url").GetString()}'");
    }

    [Test]
    public async Task SaveDemoAsset_ShouldPinTheShapeOfTheResult()
    {
        var project = await ProjectAsync();

        var result = await OkAsync("save_demo_asset", project, """{"name":"Bed","kind":"music","file_name":"bed.mp3"}""");

        result.EnumerateObject().Select(p => p.Name).Order()
            .ShouldBe(["command", "expires_at", "file_name", "kind", "name", "open_url", "project", "saved", "source", "upload_url", "when_to_use"]);
    }

    [Test]
    public async Task SaveDemoAsset_ShouldTrackOneSaveCalledEventForTheProject()
    {
        var project = await ProjectAsync();

        await CallAsync("save_demo_asset", project, """{"name":"Bed","kind":"music","file_name":"bed.mp3"}""");

        var tracked = await Usage.WaitForAsync(e => e.Name == UsageEventNames.ProjectDemoAssetMcpSaveCalled && e.ProjectId == project.Id, Wait);
        tracked.Source.ShouldBe("tool:save_demo_asset");
    }
}
