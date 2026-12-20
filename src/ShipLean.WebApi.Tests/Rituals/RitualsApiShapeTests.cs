using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Application.Features.Rituals.Admin;
using ShipLean.Application.Features.Rituals.Runs;
using ShipLean.Application.Features.Rituals.Views;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Rituals;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Rituals;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Rituals;

// Each ritual route answers the shape pinned in DtoFixtures/rituals for an admin, refuses a member on an admin route with forbidden, refuses
// someone outside the project with not_found and refuses everyone with rituals_disabled while Rituals is off. SHIP has Rituals on: Joel is its
// admin, Mei a member and Kai in no project. The off cases run on a project of their own, where Joel is admin and Rituals is off.
[TestFixture]
public class RitualsApiShapeTests : ApiFixture
{
    private const string Ritual = "0000000f-0000-4000-8001-000000000002";
    private const string Run = "0000000f-0000-4000-8002-000000000002";
    private const string PutBody = """{"name":"Nightly dependency check","prompt":"Check this repository for outdated and vulnerable packages.","schedule":{"kind":"daysOfWeek","time":"02:00","days":[1,2,3,4,5],"dayOfMonth":null,"everyHours":null,"cron":null},"connectionId":null,"enabled":true}""";

    private Guid _off;

    // The views, the admin service and Run now answer from the pinned fixtures, as the temporary services did, because the real ones read rows and
    // labels of the day (Rituals/Views, Rituals/Admin and Rituals/Runs test them).
    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.Replace(ServiceDescriptor.Scoped<IRitualViews, FixtureRitualViews>());
        services.Replace(ServiceDescriptor.Scoped<IRitualAdmin, FixtureRitualAdmin>());
        services.Replace(ServiceDescriptor.Scoped<IRitualRunNow, FixtureRitualRunNow>());
    };

    // Run now as the pinned fixture has it: the access, role and gate checks of the real one, then the run id of the fixture.
    private sealed class FixtureRitualRunNow(IProjectAccess access, IRitualsGate gate) : IRitualRunNow
    {
        public async Task<RitualRunNowDto> RunAsync(Guid projectId, Guid ritualId, CancellationToken cancellationToken)
        {
            await access.RequireAsync(projectId, ProjectRole.Admin, cancellationToken);
            await gate.RequireEnabledAsync(projectId, cancellationToken);
            return new RitualRunNowDto(new Guid("0193e000-0000-7000-8000-000000000106"));
        }
    }

    // The route, its HTTP method, its path after api/projects/{projectId}/, its body, the status it answers and what it answers (a fixture or a literal).
    public sealed record Route(string Name, string Method, string Path, string? Body, HttpStatusCode Status, string? Answer, bool Admin)
    {
        public JsonNode? Expected
        {
            get
            {
                if (Answer is null)
                {
                    return null;
                }

                return Answer.EndsWith(".json", StringComparison.Ordinal) ? RitualFixtures.Read(Answer) : JsonNode.Parse(Answer);
            }
        }
    }

    private static IEnumerable<Route> Routes() =>
    [
        new("list", "GET", "rituals", null, HttpStatusCode.OK, "ritual-list.json", false),
        new("mark", "GET", "rituals/mark", null, HttpStatusCode.OK, "ritual-mark.json", false),
        new("form", "GET", $"rituals/form?ritualId={Ritual}", null, HttpStatusCode.OK, "ritual-form.json", true),
        new("schedule-preview", "POST", "rituals/schedule-preview", """{"schedule":{"kind":"daysOfWeek","time":"02:00","days":[1,2,3,4,5],"dayOfMonth":null,"everyHours":null,"cron":null}}""", HttpStatusCode.OK, "ritual-schedule-preview.json", true),
        new("create", "POST", "rituals", PutBody, HttpStatusCode.OK, """{"id":"0193e000-0000-7000-8000-000000000002"}""", true),
        new("get", "GET", $"rituals/{Ritual}", null, HttpStatusCode.OK, "ritual.json", false),
        new("update", "PUT", $"rituals/{Ritual}", PutBody, HttpStatusCode.NoContent, null, true),
        new("enabled", "PUT", $"rituals/{Ritual}/enabled", """{"enabled":false}""", HttpStatusCode.NoContent, null, true),
        new("run-now", "POST", $"rituals/{Ritual}/run-now", null, HttpStatusCode.OK, """{"runId":"0193e000-0000-7000-8000-000000000106"}""", true),
        new("runs", "GET", $"rituals/{Ritual}/runs", null, HttpStatusCode.OK, "ritual-runs.json", false),
        new("run", "GET", $"rituals/{Ritual}/runs/{Run}", null, HttpStatusCode.OK, "ritual-run.json", false),
        new("seen", "POST", $"rituals/{Ritual}/runs/{Run}/seen", null, HttpStatusCode.NoContent, null, true),
        new("reply", "POST", $"rituals/{Ritual}/runs/{Run}/reply", """{"text":"3.2 is released."}""", HttpStatusCode.NoContent, null, true),
        new("stop", "POST", $"rituals/{Ritual}/runs/{Run}/stop", null, HttpStatusCode.NoContent, null, true),
    ];

    public static IEnumerable<TestCaseData> AllRoutes() => Routes().Select(r => new TestCaseData(r).SetArgDisplayNames(r.Name));

    public static IEnumerable<TestCaseData> ReadRoutes() => Routes().Where(r => !r.Admin).Select(r => new TestCaseData(r).SetArgDisplayNames(r.Name));

    public static IEnumerable<TestCaseData> AdminRoutes() => Routes().Where(r => r.Admin).Select(r => new TestCaseData(r).SetArgDisplayNames(r.Name));

    [OneTimeSetUp]
    public async Task ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        _off = (await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin))).Id;
    }

    private static Task<HttpResponseMessage> SendAsync(ApiClient api, Route route, Guid projectId)
    {
        var url = $"api/projects/{projectId}/{route.Path}";
        object? body = route.Body is null ? null : JsonNode.Parse(route.Body);
        return route.Method switch
        {
            "GET" => api.GetAsync(url),
            "POST" => api.PostJsonAsync(url, body),
            "PUT" => api.PutJsonAsync(url, body),
            _ => throw new InvalidOperationException($"No call for {route.Method}."),
        };
    }

    [TestCaseSource(nameof(AllRoutes))]
    public async Task Route_WhenAdmin_ShouldAnswerItsFixtureShape(Route route)
    {
        using var response = await SendAsync(Api, route, SeedIds.Projects.Ship);

        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(route.Status, text);
        (route.Expected is null ? text.Length == 0 : JsonNode.DeepEquals(JsonNode.Parse(text), route.Expected)).ShouldBeTrue(text);
    }

    [TestCaseSource(nameof(ReadRoutes))]
    public async Task Route_WhenMemberOnARead_ShouldAnswerItsFixtureShape(Route route)
    {
        using var response = await SendAsync(Api.ActingAs(TestUser.Mei), route, SeedIds.Projects.Ship);

        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(route.Status, text);
        JsonNode.DeepEquals(JsonNode.Parse(text), route.Expected).ShouldBeTrue(text);
    }

    [TestCaseSource(nameof(AdminRoutes))]
    public async Task Route_WhenMemberOnAnAdminRoute_ShouldBeForbidden(Route route)
    {
        using var response = await SendAsync(Api.ActingAs(TestUser.Mei), route, SeedIds.Projects.Ship);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.Forbidden);
    }

    [TestCaseSource(nameof(AllRoutes))]
    public async Task Route_WhenOutsideTheProject_ShouldBeNotFound(Route route)
    {
        using var response = await SendAsync(Api.ActingAs(TestUser.Kai), route, SeedIds.Projects.Ship);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [TestCaseSource(nameof(AllRoutes))]
    public async Task Route_WhenRitualsOff_ShouldRefuseWithRitualsDisabled(Route route)
    {
        using var response = await SendAsync(Api, route, _off);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.RitualsDisabled);
    }

    [Test]
    public async Task Form_WhenNoRitualIdGiven_ShouldHaveNoRitual()
    {
        using var response = await Api.GetAsync($"api/projects/{SeedIds.Projects.Ship}/rituals/form");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var form = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
        (form["ritual"], form["connections"]!.AsArray().Count).ShouldBe((null, 2));
    }
}
