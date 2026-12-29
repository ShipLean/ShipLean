using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.Tours;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Tours;

// The `tours` preference and what /api/me says about it, with the real tour state. Joel's tests each save what they read.
[TestFixture]
public class TourPreferenceTests : ApiFixture
{
    private const string Path = "api/me/preferences/tours";

    protected override Action<IServiceCollection>? ConfigureTestServices => TourServices.Register;

    private async Task<HttpResponseMessage> PutRawAsync(string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await Client.PutAsync(Path, content);
    }

    private async Task SaveAsync(string json)
    {
        using var response = await PutRawAsync(json);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private async Task<JsonNode> ReadToursAsync() => (await Api.GetJsonAsync<JsonNode>("/api/me"))["tours"]!;

    private static void ShouldBeTours(JsonNode tours, string seen)
        => JsonNode.DeepEquals(tours, JsonNode.Parse($$"""{"enabled":true,"seen":{{seen}}}""")).ShouldBeTrue(tours.ToJsonString());

    private static string Entries(int count) => "{" + string.Join(",", Enumerable.Range(1, count).Select(i => $"\"tour-{i}\":1")) + "}";

    // Kai: no test saves anything as them.
    [Test]
    public async Task Me_WhenNothingSaved_ShouldShowEnabledAndEmpty()
    {
        var me = await Api.ActingAs(TestUser.Kai).GetJsonAsync<JsonNode>("/api/me");

        me["tours"]!.ToJsonString().ShouldBe("""{"enabled":true,"seen":{}}""");
    }

    [Test]
    public async Task PutTours_WhenValid_ShouldShowOnMe()
    {
        using var response = await PutRawAsync("""{"board-intro":2,"x":1}""");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        ShouldBeTours(await ReadToursAsync(), """{"board-intro":2,"x":1}""");
    }

    [Test]
    public async Task PutTours_WhenEmptyObject_ShouldBeAccepted()
    {
        await SaveAsync("""{"board-intro":1}""");

        using var response = await PutRawAsync("{}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        ShouldBeTours(await ReadToursAsync(), "{}");
    }

    private static IEnumerable<TestCaseData> AtTheLimits()
    {
        yield return new TestCaseData(Entries(200)).SetArgDisplayNames("200 entries");
        yield return new TestCaseData($$"""{"{{new string('a', 64)}}":1}""").SetArgDisplayNames("a key of 64 characters");
        yield return new TestCaseData("""{"a-1-b":2147483647}""").SetArgDisplayNames("the highest version");
    }

    [TestCaseSource(nameof(AtTheLimits))]
    public async Task PutTours_WhenAtTheLimit_ShouldBeAccepted(string json)
    {
        using var response = await PutRawAsync(json);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        ShouldBeTours(await ReadToursAsync(), json);
    }

    private static IEnumerable<TestCaseData> InvalidBodies()
    {
        static TestCaseData Case(string name, string json) => new TestCaseData(json).SetArgDisplayNames(name);

        yield return Case("an array", "[1]");
        yield return Case("a string", "\"a\"");
        yield return Case("null", "null");
        yield return Case("value 0", """{"a":0}""");
        yield return Case("value -1", """{"a":-1}""");
        yield return Case("value 1.5", """{"a":1.5}""");
        yield return Case("value as a string", """{"a":"1"}""");
        yield return Case("value 2147483648", """{"a":2147483648}""");
        yield return Case("key Board", """{"Board":1}""");
        yield return Case("key a_b", """{"a_b":1}""");
        yield return Case("key -a", """{"-a":1}""");
        yield return Case("key a-", """{"a-":1}""");
        yield return Case("empty key", """{"":1}""");
        yield return Case("key with a lone surrogate", """{"\ud800":1}""");
        yield return Case("key ending in a newline", """{"a\n":1}""");
        yield return Case("a key of 65 characters", $$"""{"{{new string('a', 65)}}":1}""");
        yield return Case("201 entries", Entries(201));
        yield return Case("a duplicate key", """{"a":1,"a":2}""");
        yield return Case("a bad entry after a good one", """{"a":1,"b":0}""");
    }

    [TestCaseSource(nameof(InvalidBodies))]
    public async Task PutTours_WhenInvalid_ShouldBeValidationError(string json)
    {
        await SaveAsync("""{"kept":3}""");

        using var response = await PutRawAsync(json);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.Validation);
        ShouldBeTours(await ReadToursAsync(), """{"kept":3}""");
    }

    [Test]
    public async Task ResetViews_WhenToursSaved_ShouldKeepTours()
    {
        await SaveAsync("""{"board-intro":2}""");

        using var response = await Api.PostJsonAsync("api/me/preferences/reset-views");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        ShouldBeTours(await ReadToursAsync(), """{"board-intro":2}""");
    }
}
