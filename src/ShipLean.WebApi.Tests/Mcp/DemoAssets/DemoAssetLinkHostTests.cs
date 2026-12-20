using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.DemoAssets;

// With no base_url the links are on the host the request came in on, and a cluster service name is one a laptop cannot open: both tools refuse to make a link.
[TestFixture]
public class DemoAssetLinkHostTests : DemoAssetToolFixture
{
    private string _baseUrl = string.Empty;

    [OneTimeSetUp]
    public async Task RememberBaseUrl()
    {
        await using var connection = await OpenDatabaseAsync();
        _baseUrl = await connection.QuerySingleAsync<string>("SELECT base_url FROM instance_settings");
    }

    [TearDown]
    public async Task RestoreBaseUrl() => await SetBaseUrlAsync(_baseUrl);

    private async Task SetBaseUrlAsync(string baseUrl)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE instance_settings SET base_url = @baseUrl", new { baseUrl });
    }

    // The token is bound to the host it was issued for: issue it for the service name, then clear base_url so the call has only that name.
    private async Task<McpReply> CallOnServiceHostAsync(string tool, string arguments)
    {
        const string service = "http://non-prod.shiplean.svc:8080";
        await SetBaseUrlAsync(service);
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        await SetBaseUrlAsync("");
        return await CallToolAsync(token, tool, arguments, request => request.Headers.Host = "non-prod.shiplean.svc:8080");
    }

    [Test]
    public async Task DemoAssets_WhenTheOnlyHostIsAClusterService_ShouldRefuseAndNotAdvertiseBase64()
    {
        var project = await ProjectAsync();
        await ArrangeAsync(project, a => a.WithName("Bed"));

        var (code, _, message) = Error(await CallOnServiceHostAsync("demo_assets", $$"""{"project":"{{project.Key}}"}"""));

        code.ShouldBe(ApiErrorCodes.Validation);
        message.ShouldContain("cluster service name");
        message.ShouldNotContain("base64");
    }

    [Test]
    public async Task SaveDemoAsset_WhenTheOnlyHostIsAClusterService_ShouldRefuseAndNotAdvertiseBase64()
    {
        var project = await ProjectAsync();

        var (code, _, message) = Error(await CallOnServiceHostAsync("save_demo_asset", $$"""{"project":"{{project.Key}}","name":"Bed","kind":"music","file_name":"bed.mp3"}"""));

        code.ShouldBe(ApiErrorCodes.Validation);
        message.ShouldContain("cluster service name");
        message.ShouldNotContain("base64");
    }
}
