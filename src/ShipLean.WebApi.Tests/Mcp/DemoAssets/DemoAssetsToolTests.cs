using System.Net;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Mcp.DemoAssets;

// demo_assets over /mcp: each asset of the project with a link that works for 10 minutes and a command that fetches it. A project of its own for each test.
[TestFixture]
public class DemoAssetsToolTests : DemoAssetToolFixture
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private static readonly byte[] Song = [10, 11, 12, 13, 14, 15];

    [Test]
    public async Task DemoAssets_WhenTheProjectHasAssets_ShouldListThemByKindThenNameWithALinkEach()
    {
        var project = await ProjectAsync();
        await ArrangeAsync(project, a => a.WithName("Mark").OfKind(DemoAssetKind.Logo).WithFile("mark.PNG", "image/png", [1, 2]));
        await ArrangeAsync(project, a => a.WithName("Zed bed").OfKind(DemoAssetKind.Music).WithNote("Under a voice.").WithSource("Own work").WithFile("zed.mp3", "audio/mpeg", Song));
        await ArrangeAsync(project, a => a.WithName("Alpha bed").OfKind(DemoAssetKind.Music).WithFile("alpha.mp3", "audio/mpeg", [9]));
        await ArrangeAsync(project, a => a.WithName("Gone").OfKind(DemoAssetKind.Music).Removed());
        var now = Host.Services.GetRequiredService<TimeProvider>().GetUtcNow();

        var reply = await CallAsync("demo_assets", project, "{}");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        reply.ResultText().ShouldBe($"3 assets in {project.Key}. The links work for 10 minutes.");
        var result = reply.Structured();
        result.GetProperty("project").GetString().ShouldBe(project.Key);
        result.GetProperty("expires_at").GetDateTimeOffset().ShouldBeInRange(now.AddMinutes(9), now.AddMinutes(11));
        result.GetProperty("not_listed").GetInt32().ShouldBe(0);
        var assets = result.GetProperty("assets").EnumerateArray().ToList();
        assets.Select(a => a.GetProperty("name").GetString()).ShouldBe(["Alpha bed", "Zed bed", "Mark"]);
        var zed = assets[1];
        zed.GetProperty("kind").GetString().ShouldBe("music");
        zed.GetProperty("when_to_use").GetString().ShouldBe("Under a voice.");
        zed.GetProperty("source").GetString().ShouldBe("Own work");
        zed.GetProperty("file").GetString().ShouldBe("zed.mp3");
        zed.GetProperty("content_type").GetString().ShouldBe("audio/mpeg");
        zed.GetProperty("size_bytes").GetInt64().ShouldBe(Song.Length);
        assets[0].GetProperty("when_to_use").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        assets.Select(a => LocalNameOf(a.GetProperty("command").GetString()!)).ShouldBe(["asset-1.mp3", "asset-2.mp3", "asset-3.png"]);
        using var download = await Client.GetAsync(new Uri(UrlOf(zed.GetProperty("command").GetString()!)).PathAndQuery);
        download.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await download.Content.ReadAsByteArrayAsync()).ShouldBe(Song);
    }

    [Test]
    public async Task DemoAssets_WhenAVoiceFileIsListed_ShouldNameItForTheVoiceLoader()
    {
        var project = await ProjectAsync();
        await ArrangeAsync(project, a => a.WithName("Narrator voice").OfKind(DemoAssetKind.Voice).WithNote("For anna.").WithFile("narrator.safetensors", "application/octet-stream", Song));

        var reply = await CallAsync("demo_assets", project, "{}");

        var command = reply.Structured().GetProperty("assets").EnumerateArray().Single().GetProperty("command").GetString()!;
        LocalNameOf(command).ShouldBe("asset-1.safetensors");
        command.ShouldStartWith("curl --fail -sS -o asset-1.safetensors '");
    }

    [Test]
    public async Task DemoAssets_WhenAKindIsGiven_ShouldListOnlyThatKind()
    {
        var project = await ProjectAsync();
        await ArrangeAsync(project, a => a.WithName("Mark").OfKind(DemoAssetKind.Logo));
        await ArrangeAsync(project, a => a.WithName("Bed").OfKind(DemoAssetKind.Music).WithFile("bed.mp3", "audio/mpeg", Song));

        var reply = await CallAsync("demo_assets", project, """{"kind":"music"}""");

        reply.ResultText().ShouldBe($"1 music asset in {project.Key}. The links work for 10 minutes.");
        reply.Structured().GetProperty("assets").EnumerateArray().Select(a => a.GetProperty("name").GetString()).ShouldBe(["Bed"]);
    }

    [Test]
    public async Task DemoAssets_WhenTheProjectHasNone_ShouldSaySoAndIssueNoLink()
    {
        var project = await ProjectAsync();

        var reply = await CallAsync("demo_assets", project, "{}");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        reply.ResultText().ShouldBe($"{project.Key} has no assets.");
        var result = reply.Structured();
        result.GetProperty("assets").GetArrayLength().ShouldBe(0);
        result.GetProperty("expires_at").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        result.GetProperty("not_listed").GetInt32().ShouldBe(0);
        (await LinkCountAsync(project)).ShouldBe(0);
    }

    [Test]
    public async Task DemoAssets_WhenTheProjectHasNoAssetOfTheKind_ShouldNameTheKind()
    {
        var project = await ProjectAsync();
        await ArrangeAsync(project, a => a.WithName("Mark").OfKind(DemoAssetKind.Logo));

        var reply = await CallAsync("demo_assets", project, """{"kind":"music"}""");

        reply.ResultText().ShouldBe($"{project.Key} has no music assets.");
        reply.Structured().GetProperty("assets").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task DemoAssets_WhenTheKindIsUnknown_ShouldRefuseOnKind()
    {
        var project = await ProjectAsync();

        var (code, field, _) = Error(await CallAsync("demo_assets", project, """{"kind":"sound effect"}"""));

        code.ShouldBe(ApiErrorCodes.Validation);
        field.ShouldBe("kind");
    }

    [Test]
    public async Task DemoAssets_WhenOver100Assets_ShouldListTheFirst100AndCountTheRest()
    {
        var project = await ProjectAsync();
        await using (var database = await OpenDatabaseAsync())
        {
            // 101 assets with rows only: the tool reads rows and never opens a file.
            await database.ExecuteAsync(
                """
                WITH files AS (
                    INSERT INTO attachment (id, project_id, name, content_type, size_bytes, storage_ref, uploaded_by, created_at)
                    SELECT gen_random_uuid(), @project, 'f' || n || '.mp3', 'audio/mpeg', 3, 'attachments/none-' || n, @user, now() FROM generate_series(1, 101) AS n
                    RETURNING id, name
                )
                INSERT INTO demo_asset (id, project_id, attachment_id, name, kind, created_by, created_at, updated_by, updated_at)
                SELECT gen_random_uuid(), @project, id, 'Track ' || lpad(substr(name, 2, length(name) - 5), 3, '0'), 'music', @user, now(), @user, now() FROM files
                """,
                new { project = project.Id, user = SeedIds.Users.Joel });
        }

        var reply = await CallAsync("demo_assets", project, "{}");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var result = reply.Structured();
        result.GetProperty("assets").GetArrayLength().ShouldBe(100);
        result.GetProperty("not_listed").GetInt32().ShouldBe(1);
        reply.ResultText().ShouldBe($"100 assets in {project.Key}. The links work for 10 minutes. 1 not listed: ask for one kind at a time.");
        (await LinkCountAsync(project)).ShouldBe(100);
    }

    [Test]
    public async Task DemoAssets_WhenAMemberAsks_ShouldList()
    {
        var project = await ProjectAsync();
        await ArrangeAsync(project, a => a.WithName("Bed").OfKind(DemoAssetKind.Music));

        var reply = await CallAsync("demo_assets", project, "{}", TestUser.Priya);

        reply.IsToolError().ShouldBeFalse(reply.Body);
        reply.Structured().GetProperty("assets").GetArrayLength().ShouldBe(1);
    }

    [Test]
    public async Task DemoAssets_WhenTheCallerIsNotInTheProject_ShouldAnswerAsForAProjectThatDoesNotExist()
    {
        var project = await ProjectAsync();
        await ArrangeAsync(project, a => a.WithName("Bed").OfKind(DemoAssetKind.Music));

        var (code, _, message) = Error(await CallAsync("demo_assets", project, "{}", TestUser.Tom));
        var (unknownCode, _, unknownMessage) = Error(await CallAsync("demo_assets", null, """{"project":"ZZZZ"}""", TestUser.Tom));

        code.ShouldBe(ApiErrorCodes.NotFound);
        (code, message).ShouldBe((unknownCode, unknownMessage));
        (await LinkCountAsync(project)).ShouldBe(0);
    }

    [Test]
    public async Task DemoAssets_ShouldPinTheShapeOfTheResult()
    {
        var project = await ProjectAsync();
        await ArrangeAsync(project, a => a.WithName("Bed").OfKind(DemoAssetKind.Music));

        var result = (await CallAsync("demo_assets", project, "{}")).Structured();

        result.EnumerateObject().Select(p => p.Name).Order().ShouldBe(["assets", "expires_at", "not_listed", "open_url", "project"]);
        result.GetProperty("assets")[0].EnumerateObject().Select(p => p.Name).Order()
            .ShouldBe(["command", "content_type", "file", "kind", "name", "size_bytes", "source", "when_to_use"]);
        result.GetProperty("open_url").GetString().ShouldEndWith($"/p/{project.Key}/settings/demos");
    }

    [Test]
    public async Task DemoAssets_WhenAFileNameHoldsShellText_ShouldShowItInFileAndKeepItOutOfCommand()
    {
        const string hostile = "a';rm -rf x.mp3";
        var project = await ProjectAsync();
        await ArrangeAsync(project, a => a.WithName("Hostile '; rm -rf ~ ; '").OfKind(DemoAssetKind.Music).WithNote("$(touch pwned)").WithSource("`id`").WithFile(hostile, "audio/mpeg", Song));

        var line = (await CallAsync("demo_assets", project, "{}")).Structured().GetProperty("assets")[0];

        // The control: the name is in the data fields, so the check below can see it when it is there.
        line.GetProperty("file").GetString().ShouldBe(hostile);
        line.GetProperty("name").GetString()!.ShouldContain("rm -rf");
        var command = line.GetProperty("command").GetString()!;
        command.ShouldNotContain("rm -rf");
        command.ShouldNotContain("a';");
        command.ShouldNotContain("pwned");
        command.ShouldNotContain("`");
        Regex.IsMatch(command, @"^curl --fail -sS -o asset-1\.mp3 'https?://[^' ]+/api/downloads/demo-asset\?token=[A-Za-z0-9_-]+'$").ShouldBeTrue(command);
    }

    [Test]
    public async Task DemoAssets_ShouldTrackOneListedEventForTheProject()
    {
        var project = await ProjectAsync();

        await CallAsync("demo_assets", project, "{}");

        var tracked = await Usage.WaitForAsync(e => e.Name == UsageEventNames.ProjectDemoAssetsListed && e.ProjectId == project.Id, Wait);
        tracked.Source.ShouldBe("tool:demo_assets");
    }

    private static string UrlOf(string command) => command[(command.IndexOf('\'', StringComparison.Ordinal) + 1)..^1];

    private static string LocalNameOf(string command) => Regex.Match(command, @"-o (\S+) '").Groups[1].Value;

    private async Task<int> LinkCountAsync(ShipLean.WebApi.Tests.ProjectSettings.Api.ArrangedProject project)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM transfer_token WHERE project_id = @id", new { id = project.Id });
    }
}
