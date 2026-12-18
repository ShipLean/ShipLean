using ShipLean.Application.Features.TaskChanges.Hosts;
using ShipLean.Contracts.Links;
using ShipLean.Contracts.TaskChanges;
using ShipLean.TestSupport.Http;
using ShipLean.WebApi.Tests.Links.GitHub;
using Shouldly;

namespace ShipLean.WebApi.Tests.TaskChanges.Hosts;

// GitHubCodeHost against a stub of the GitHub API: https for the token cases, plain http to show the token never goes there.
[TestFixture]
public class GitHubCodeHostTests
{
    private const string Sha = "a81d4e0b2c3d4e5f60718293a4b5c6d7e8f90123";
    private const string CommitPath = "/repos/acme/storefront/commits/" + Sha;
    private static readonly RepoRef Repo = new(CodeProvider.Github, "github.com", "acme/storefront");

    private HttpsStubServer _server = null!;
    private RecordingHttpClientFactory _clients = null!;

    [SetUp]
    public async Task StartServerAsync()
    {
        _server = await HttpsStubServer.StartAsync();
        _clients = new RecordingHttpClientFactory();
    }

    [TearDown]
    public async Task StopServerAsync() => await _server.DisposeAsync();

    private GitHubCodeHost HostOn(Uri api, string? token = "t0ken")
        => new(_clients, new FixedIntegrationSettings(new IntegrationSettingsDto(token, api.AbsoluteUri, null, null, [])));

    private const string CommitJson = $$"""
        { "sha": "{{Sha}}", "parents": [ { "sha": "9f8e7d6c5b4a39281706f5e4d3c2b1a098765432" } ],
          "commit": { "message": "Add retry\n\nLonger body", "author": { "name": "Mira", "date": "2026-11-12T08:30:00Z" } },
          "stats": { "additions": 7, "deletions": 3, "total": 10 },
          "files": [ { "filename": "src/cart.ts" }, { "filename": "src/pay.ts" } ] }
        """;

    [Test]
    public async Task GitHubCodeHost_WhenCommitRead_ShouldMapMetaPathsAndFullSha()
    {
        _server.Respond($"/repos/acme/storefront/commits/{Sha[..7]}", CommitJson);

        var read = await HostOn(_server.BaseAddress).ReadCommitAsync(Repo, Sha[..7]);

        read.Status.ShouldBe(CommitReadStatus.Found);
        var meta = read.Meta!;
        meta.Sha.ShouldBe(Sha);
        meta.ParentShas.ShouldBe(["9f8e7d6c5b4a39281706f5e4d3c2b1a098765432"]);
        meta.Subject.ShouldBe("Add retry");
        meta.AuthorName.ShouldBe("Mira");
        meta.AuthoredAt.ShouldBe(new DateTimeOffset(2026, 11, 12, 8, 30, 0, TimeSpan.Zero));
        meta.Additions.ShouldBe(7);
        meta.Deletions.ShouldBe(3);
        meta.Paths.ShouldBe(["src/cart.ts", "src/pay.ts"]);
    }

    [Test]
    public async Task GitHubCodeHost_When404OnRepo_ShouldReturnUnreadable()
    {
        var read = await HostOn(_server.BaseAddress).ReadCommitAsync(Repo, Sha);

        read.Status.ShouldBe(CommitReadStatus.Unreadable);
        _server.Requests.ShouldBe([$"GET {CommitPath}", "GET /repos/acme/storefront"]);
    }

    [Test]
    public async Task GitHubCodeHost_When404OnCommitInAReadableRepo_ShouldReturnMissing()
    {
        _server.Respond("/repos/acme/storefront", "{}");

        (await HostOn(_server.BaseAddress).ReadCommitAsync(Repo, Sha)).Status.ShouldBe(CommitReadStatus.Missing);
    }

    [Test]
    public async Task GitHubCodeHost_When422OnCommit_ShouldReturnMissing()
    {
        _server.Respond(CommitPath, "{}", status: 422);

        (await HostOn(_server.BaseAddress).ReadCommitAsync(Repo, Sha)).Status.ShouldBe(CommitReadStatus.Missing);
    }

    [TestCase(401)]
    [TestCase(403)]
    [TestCase(500)]
    public async Task GitHubCodeHost_WhenTheHostRefuses_ShouldReturnUnreadable(int status)
    {
        _server.Respond(CommitPath, "{}", status: status);

        (await HostOn(_server.BaseAddress).ReadCommitAsync(Repo, Sha)).Status.ShouldBe(CommitReadStatus.Unreadable);
    }

    [Test]
    public async Task GitHubCodeHost_WhenTheHostIsDown_ShouldReturnUnreadable()
    {
        var down = _server.BaseAddress;
        await _server.DisposeAsync();

        (await HostOn(down).ReadCommitAsync(Repo, Sha)).Status.ShouldBe(CommitReadStatus.Unreadable);
        _server = await HttpsStubServer.StartAsync();
    }

    [Test]
    public async Task GitHubCodeHost_WhenHttpScheme_ShouldNotSendToken()
    {
        await using var http = await StubHttpServer.StartAsync();
        http.Respond(CommitPath, CommitJson, "application/json");

        var read = await HostOn(http.BaseAddress).ReadCommitAsync(Repo, Sha);

        read.Status.ShouldBe(CommitReadStatus.Found);
        _clients.Requests.ShouldNotBeEmpty();
        _clients.Requests.ShouldAllBe(r => r.Headers.Authorization == null);
    }

    [Test]
    public async Task GitHubCodeHost_WhenHttps_ShouldSendTokenAsBearer()
    {
        _server.Respond(CommitPath, CommitJson);

        await HostOn(_server.BaseAddress).ReadCommitAsync(Repo, Sha);

        _clients.Requests[0].Headers.Authorization!.ToString().ShouldBe("Bearer t0ken");
    }

    [Test]
    public async Task GitHubCodeHost_WhenPatchRead_ShouldAskForTheDiffFormat()
    {
        const string Diff = "diff --git a/x b/x\n--- a/x\n+++ b/x\n@@ -1 +1 @@\n-a\n+b\n";
        _server.Respond(CommitPath, Diff);

        var patch = await HostOn(_server.BaseAddress).ReadPatchAsync(Repo, Sha);

        patch.Status.ShouldBe(CommitReadStatus.Found);
        patch.UnifiedDiff.ShouldBe(Diff);
        _clients.Requests[0].Headers.Accept.Single().MediaType.ShouldBe("application/vnd.github.diff");
    }

    // The http stub, because HttpsStubServer's fallback route skips paths that end like a file name (aaa...bbb).
    [Test]
    public async Task GitHubCodeHost_WhenRangeRead_ShouldCompareBaseToHead()
    {
        await using var http = await StubHttpServer.StartAsync();
        http.Respond("/repos/acme/storefront/compare/aaa...bbb", "diff --git a/x b/x\n", "text/plain");

        var patch = await HostOn(http.BaseAddress).ReadRangePatchAsync(Repo, "aaa", "bbb");

        http.Requests.ShouldBe(["GET /repos/acme/storefront/compare/aaa...bbb"]);
        patch.Status.ShouldBe(CommitReadStatus.Found);
    }

    // The http stub for file reads too: their paths end like a file name.
    [Test]
    public async Task GitHubCodeHost_WhenFileRead_ShouldAskForTheRawFileOnTheRef()
    {
        await using var http = await StubHttpServer.StartAsync();
        http.Respond("/repos/acme/storefront/contents/web/src/shoot.tsx", "export const MaxShots = 12;\n", "text/plain");

        var file = await HostOn(http.BaseAddress).ReadFileAsync(Repo, "feat/quotes", "web/src/shoot.tsx");

        file.Status.ShouldBe(CommitReadStatus.Found);
        file.Text.ShouldBe("export const MaxShots = 12;\n");
        http.Requests.ShouldBe(["GET /repos/acme/storefront/contents/web/src/shoot.tsx?ref=feat%2Fquotes"]);
        _clients.Requests[0].Headers.Accept.Single().MediaType.ShouldBe("application/vnd.github.raw+json");
    }

    [Test]
    public async Task GitHubCodeHost_WhenFile404InAReadableRepo_ShouldReturnMissing()
    {
        await using var http = await StubHttpServer.StartAsync();
        http.Respond("/repos/acme/storefront", "{}", "application/json");

        var file = await HostOn(http.BaseAddress).ReadFileAsync(Repo, "main", "web/src/shoot.ts");

        file.Status.ShouldBe(CommitReadStatus.Missing);
        file.Text.ShouldBeNull();
    }

    [Test]
    public async Task GitHubCodeHost_WhenFile404OnRepo_ShouldReturnUnreadable()
    {
        await using var http = await StubHttpServer.StartAsync();

        (await HostOn(http.BaseAddress).ReadFileAsync(Repo, "main", "web/src/shoot.tsx")).Status.ShouldBe(CommitReadStatus.Unreadable);
        http.Requests.ShouldBe(["GET /repos/acme/storefront/contents/web/src/shoot.tsx?ref=main", "GET /repos/acme/storefront"]);
    }

    [TestCase("../../user")]
    [TestCase("/web/src/shoot.tsx")]
    [TestCase("web//shoot.tsx")]
    public async Task GitHubCodeHost_WhenFilePathIsNotPlain_ShouldReturnMissingWithoutAsking(string path)
    {
        await using var http = await StubHttpServer.StartAsync();

        (await HostOn(http.BaseAddress).ReadFileAsync(Repo, "main", path)).Status.ShouldBe(CommitReadStatus.Missing);
        http.Requests.ShouldBeEmpty();
    }

    private const string HeadJson = $$"""
        { "sha": "{{Sha}}", "commit": { "message": "Tidy", "author": { "name": "Mira", "date": "2026-11-12T08:30:00Z" }, "committer": { "name": "Mira", "date": "2026-11-12T09:45:00Z" } } }
        """;

    [Test]
    public async Task GitHubCodeHost_WhenHeadRead_ShouldReturnShaAndCommitterDate()
    {
        _server.Respond("/repos/acme/storefront/commits/main", HeadJson);

        var head = await HostOn(_server.BaseAddress).ReadHeadAsync(Repo, "main");

        head.Status.ShouldBe(CommitReadStatus.Found);
        head.Sha.ShouldBe(Sha);
        head.CommittedAt.ShouldBe(new DateTimeOffset(2026, 11, 12, 9, 45, 0, TimeSpan.Zero));
    }

    [Test]
    public async Task GitHubCodeHost_WhenBranchHasASlash_ShouldSendItAsOneSegment()
    {
        _server.Respond("/repos/acme/storefront/commits/feat%2Fdesign", HeadJson);

        var head = await HostOn(_server.BaseAddress).ReadHeadAsync(Repo, "feat/design");

        head.Status.ShouldBe(CommitReadStatus.Found);
        _server.Requests.ShouldBe(["GET /repos/acme/storefront/commits/feat%2Fdesign"]);
    }

    [Test]
    public async Task GitHubCodeHost_WhenBranchMissingInAReadableRepo_ShouldReturnMissingHead()
    {
        _server.Respond("/repos/acme/storefront", "{}");

        var head = await HostOn(_server.BaseAddress).ReadHeadAsync(Repo, "nope");

        head.Status.ShouldBe(CommitReadStatus.Missing);
        head.Sha.ShouldBeNull();
    }

    [Test]
    public async Task GitHubCodeHost_WhenRepoUnreadableForHead_ShouldReturnUnreadable()
    {
        var head = await HostOn(_server.BaseAddress).ReadHeadAsync(Repo, "main");

        head.Status.ShouldBe(CommitReadStatus.Unreadable);
        _server.Requests.ShouldBe(["GET /repos/acme/storefront/commits/main", "GET /repos/acme/storefront"]);
    }

    [Test]
    public async Task GitHubCodeHost_WhenTreeRead_ShouldListFilesOnly()
    {
        _server.Respond($"/repos/acme/storefront/git/trees/{Sha}", """
            { "sha": "t", "truncated": false, "tree": [
              { "path": "design", "type": "tree" }, { "path": "design/README.md", "type": "blob" },
              { "path": "sub", "type": "commit" }, { "path": "src/a.ts", "type": "blob" } ] }
            """);

        var tree = await HostOn(_server.BaseAddress).ReadTreeAsync(Repo, Sha);

        tree.Status.ShouldBe(CommitReadStatus.Found);
        tree.Paths.ShouldBe(["design/README.md", "src/a.ts"]);
        tree.Truncated.ShouldBeFalse();
    }

    [Test]
    public async Task GitHubCodeHost_WhenTreeTruncated_ShouldSayTruncated()
    {
        _server.Respond($"/repos/acme/storefront/git/trees/{Sha}", """{ "truncated": true, "tree": [ { "path": "a", "type": "blob" } ] }""");

        var tree = await HostOn(_server.BaseAddress).ReadTreeAsync(Repo, Sha);

        tree.Status.ShouldBe(CommitReadStatus.Found);
        tree.Truncated.ShouldBeTrue();
    }

    [Test]
    public async Task GitHubCodeHost_WhenShaMissingForTree_ShouldReturnMissing()
    {
        _server.Respond("/repos/acme/storefront", "{}");

        var tree = await HostOn(_server.BaseAddress).ReadTreeAsync(Repo, Sha);

        tree.Status.ShouldBe(CommitReadStatus.Missing);
        tree.Paths.ShouldBeEmpty();
    }

    [Test]
    public async Task GitHubCodeHost_WhenRepoUnreadableForTree_ShouldReturnUnreadable()
    {
        var tree = await HostOn(_server.BaseAddress).ReadTreeAsync(Repo, Sha);

        tree.Status.ShouldBe(CommitReadStatus.Unreadable);
    }
}
