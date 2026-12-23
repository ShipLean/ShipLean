using System.Net;
using System.Reflection;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelContextProtocol.Server;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Features.Mcp.Contracts;
using ShipLean.WebApi.Tests.Mcp.Payloads;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Retros.Analysis;

// record_retro_analysis (C2): the tool surface, the plan token (a digest of the arguments, as capture_plan seals it) and the shape of the result, over the fake writer.
[TestFixture]
public class RecordRetroAnalysisContractTests : McpFixture
{
    private string _featureKey = string.Empty;
    private Guid _feature;
    private Guid _retro;

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.RemoveAll<IToolPayloads>();
        services.AddSingleton<FakeToolPayloads>();
        services.AddSingleton<IToolPayloads>(sp => sp.GetRequiredService<FakeToolPayloads>());
    };

    private FakeToolPayloads Payloads => Host.Services.GetRequiredService<FakeToolPayloads>();

    [OneTimeSetUp]
    public async Task ArrangeFeature()
    {
        await using var connection = await OpenDatabaseAsync();
        _feature = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").WithTitle("Record contract").InsertAsync(connection);
        _featureKey = await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @feature", new { feature = _feature });
        _retro = await new ShipLean.TestSupport.Retros.RetroSeed(connection, SeedIds.Projects.Ship)
            .RetroAsync(new ShipLean.TestSupport.Retros.RetroSeedRetro(SeedIds.Users.Joel, WorkItemId: _feature, AgentName: "contract-agent"));
    }

    // A real undecided point on the Feature's retro: the writer checks the points against the database, and an apply decides the point, so each test takes its own.
    private async Task<Guid> PointAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        var seed = new ShipLean.TestSupport.Retros.RetroSeed(connection, SeedIds.Projects.Ship);
        return await seed.PointAsync(_retro, new ShipLean.TestSupport.Retros.RetroSeedPoint(ShipLean.Contracts.Retros.RetroCategory.WentBadly, "Contract point"));
    }

    [Test]
    public void Tool_WhenListed_ShouldHaveItsScope()
    {
        var tool = typeof(ApiMarker).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            .Single(method => method.GetCustomAttribute<McpServerToolAttribute>()?.Name == "record_retro_analysis");

        var scope = tool.GetCustomAttribute<McpScopeAttribute>()!;

        scope.Scope.ShouldBe(McpScopes.Plan);
        scope.PreviewScope.ShouldBe(McpScopes.Read);
    }

    [Test]
    public async Task Preview_ShouldReturnAPlanAndTheC2Shape()
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "record_retro_analysis", Arguments(await PointAsync(), "Fix one"));

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var result = reply.Structured();
        result.GetProperty("applied").GetBoolean().ShouldBeFalse();
        result.GetProperty("plan").GetString().ShouldNotBeNullOrEmpty();
        result.GetProperty("expires_in_minutes").GetInt32().ShouldBe(15);
        Names(result).ShouldBe(
            ["project", "open_url", "applied", "funnel", "patterns", "would_create", "would_add", "skipped", "warnings", "analysis_id", "created", "plan", "expires_in_minutes", "actions_project"], ignoreOrder: true);
        Names(result.GetProperty("funnel")).ShouldBe(
            ["points_in", "noise", "folded", "one_off", "generic", "clustered", "clustered_percent", "unclustered", "patterns_problem", "patterns_went_well", "fixes_proposed", "already_enforced_fully", "already_enforced_partly", "discarded", "actions_new", "actions_added"],
            ignoreOrder: true);
        var pattern = result.GetProperty("patterns")[0];
        Names(pattern).ShouldBe(["ref", "kind", "title", "rank", "continues", "evidence"], ignoreOrder: true);
        pattern.GetProperty("ref").GetString().ShouldBe("p1");
        Names(pattern.GetProperty("evidence")).ShouldBe(["points", "items", "features", "sprints", "agents", "first_logged", "last_logged"], ignoreOrder: true);
        Names(result.GetProperty("would_create")[0]).ShouldBe(["title", "fix_type", "theme", "covers", "possible_duplicates", "description", "acceptance_criteria", "question"], ignoreOrder: true);
    }

    [Test]
    public async Task Apply_WhenSameArguments_ShouldApply()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWritePlan);
        var point = await PointAsync();
        var preview = await CallToolAsync(token, "record_retro_analysis", Arguments(point, "Fix one"));

        var applied = await CallToolAsync(token, "record_retro_analysis", Arguments(point, "Fix one", Plan(preview)));

        applied.IsToolError().ShouldBeFalse(applied.Body);
        applied.Structured().GetProperty("applied").GetBoolean().ShouldBeTrue();
        applied.Structured().GetProperty("analysis_id").GetGuid().ShouldNotBe(Guid.Empty);
        applied.Structured().GetProperty("created").GetArrayLength().ShouldBeGreaterThan(0);
    }

    [Test]
    public async Task Apply_WhenArgumentsChanged_ShouldBeRefused()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWritePlan);
        var point = await PointAsync();
        var preview = await CallToolAsync(token, "record_retro_analysis", Arguments(point, "Fix one"));

        var refused = await CallToolAsync(token, "record_retro_analysis", Arguments(point, "Fix two", Plan(preview)));

        ErrorField(refused).ShouldBe(("validation", "plan"));
    }

    [Test]
    public async Task Apply_WhenReadOnlyToken_ShouldBeForbidden()
    {
        var point = await PointAsync();
        var preview = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "record_retro_analysis", Arguments(point, "Fix one"));

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "record_retro_analysis", Arguments(point, "Fix one", Plan(preview)));

        reply.Status.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Preview_WhenSentAsPayload_ShouldMatchInline()
    {
        var (token, authorization) = await AgentAsync(ReadWritePlan);
        var point = await PointAsync();
        var inline = Arguments(point, "Fix one");
        var payload = Payloads.AddObject("record_retro_analysis", inline, SeedIds.Users.Joel, authorization);
        var byPayload = $$"""{"project":"SHIP","payload":"{{payload}}"}""";

        var inlinePreview = await CallToolAsync(token, "record_retro_analysis", inline);
        var payloadPreview = await CallToolAsync(token, "record_retro_analysis", byPayload);
        var applied = await CallToolAsync(token, "record_retro_analysis", $$"""{"project":"SHIP","payload":"{{payload}}","plan":"{{Plan(inlinePreview)}}"}""");

        payloadPreview.IsToolError().ShouldBeFalse(payloadPreview.Body);
        payloadPreview.Structured().GetProperty("funnel").GetRawText().ShouldBe(inlinePreview.Structured().GetProperty("funnel").GetRawText());
        payloadPreview.Structured().GetProperty("patterns").GetRawText().ShouldBe(inlinePreview.Structured().GetProperty("patterns").GetRawText());
        applied.IsToolError().ShouldBeFalse(applied.Body);
        applied.Structured().GetProperty("applied").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task Preview_WhenAClusteredPointIsInNoPattern_ShouldNamePoint()
    {
        var point = Guid.NewGuid();
        var arguments = $$"""
            {"project":"SHIP","feature":"{{_featureKey}}","embedding_model":"e5-small","report_markdown":"# Report",
             "points":[{"id":"{{point}}","outcome":"clustered","generic":"Run the check first."}]}
            """;

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "record_retro_analysis", arguments);

        ErrorField(reply).ShouldBe(("validation", "points[0].outcome"));
    }

    [Test]
    public async Task Preview_WhenFixTypeIsUnknown_ShouldNameFixType()
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "record_retro_analysis", Arguments(await PointAsync(), "Fix one", fixType: "wish"));

        ErrorField(reply).ShouldBe(("validation", "fixes[0].fix_type"));
    }

    [Test]
    public async Task Preview_WhenNoScope_ShouldBeValidationNamingScope()
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "record_retro_analysis", """{"project":"SHIP","embedding_model":"e5-small","report_markdown":"# Report","points":[]}""");

        ErrorField(reply).ShouldBe(("validation", "scope"));
    }

    [Test]
    public async Task Preview_WhenFixCarriesTheNewFields_ShouldAcceptThem()
    {
        var point = await PointAsync();

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "record_retro_analysis", ArgumentsWithBrief(point, "Move the check"));

        reply.IsToolError().ShouldBeFalse(reply.Body);
        reply.Structured().GetProperty("would_create").GetArrayLength().ShouldBe(1);
        reply.Structured().GetProperty("actions_project").GetString().ShouldBe("SHIP");
    }

    [Test]
    public async Task Preview_ShouldReturnTheC4Shape()
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "record_retro_analysis", ArgumentsWithBrief(await PointAsync(), "Move the check"));

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var result = reply.Structured();
        Names(result).ShouldBe(
            ["project", "open_url", "applied", "funnel", "patterns", "would_create", "would_add", "skipped", "warnings", "analysis_id", "created", "plan", "expires_in_minutes", "actions_project"],
            ignoreOrder: true);
        Names(result.GetProperty("would_create")[0]).ShouldBe(
            ["title", "fix_type", "theme", "covers", "possible_duplicates", "description", "acceptance_criteria", "question"], ignoreOrder: true);
    }

    [Test]
    public async Task Apply_WhenAnOptionChangedSincePreview_ShouldBeRefused()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWritePlan);
        var point = await PointAsync();
        var preview = await CallToolAsync(token, "record_retro_analysis", ArgumentsWithBrief(point, "Move the check"));

        var refused = await CallToolAsync(token, "record_retro_analysis", ArgumentsWithBrief(point, "Delete the check", Plan(preview)));

        ErrorField(refused).ShouldBe(("validation", "plan"));
    }

    // The arguments are also wrong in fix_type, which would be the answer if the project were not checked first.
    [Test]
    public async Task Preview_WhenActionsProjectIsNotMine_ShouldBeNotFound()
    {
        await using var connection = await OpenDatabaseAsync();
        var theirs = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Priya, ProjectRole.Member));
        var arguments = Arguments(await PointAsync(), "Fix one", fixType: "wish").Replace("\"project\":\"SHIP\"", $"\"project\":\"SHIP\",\"actions_project\":\"{theirs.Key}\"", StringComparison.Ordinal);

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "record_retro_analysis", arguments);

        ErrorField(reply).ShouldBe(("not_found", null));
    }

    private string ArgumentsWithBrief(Guid point, string secondOption, string? plan = null)
    {
        var brief = $$"""
            "reason":"Nothing checks it.","problem":"The check runs late.",
            "examples":[{"point":"{{point}}","text":"It failed after the merge."},{"point":"{{point}}","text":"It failed in review."}],
            "options":[{"name":"Run it first","description":"Before the step.","recommended":true},{"name":"{{secondOption}}","description":"Another way.","recommended":false}],
            "questions":["Who owns it?"],"acceptance_criteria":["A late check is not possible"]
            """;
        return Arguments(point, "Fix one", plan).Replace("\"reason\":\"Nothing checks it.\"", brief, StringComparison.Ordinal);
    }

    private string Arguments(Guid point, string fixTitle, string? plan = null, string fixType = "analyzer")
    {
        var planArgument = plan is null ? string.Empty : $",\"plan\":\"{plan}\"";
        return $$"""
            {"project":"SHIP","feature":"{{_featureKey}}","embedding_model":"e5-small","rewrite_model":"claude-sonnet","report_markdown":"# Report",
             "points":[{"id":"{{point}}","outcome":"clustered","generic":"Run the check before the step it guards."}],
             "patterns":[{"ref":"p1","kind":"problem","title":"Checks run too late","lesson":"Run the check first.","asks":["Move the check"],"point_ids":["{{point}}"]}],
             "fixes":[{"pattern_ref":"p1","title":"{{fixTitle}}","fix_type":"{{fixType}}","enforcement":"notCaught","reason":"Nothing checks it."}]{{planArgument}}}
            """;
    }

    private static string Plan(McpReply preview) => preview.Structured().GetProperty("plan").GetString()!;

    private async Task<(string Token, Guid Authorization)> AgentAsync(string[] scopes)
    {
        var client = $"Record agent {Guid.NewGuid():N}";
        var token = await TokenAsync(TestUser.Joel, scopes, client);
        await using var connection = await OpenDatabaseAsync();
        var authorization = await connection.QuerySingleAsync<Guid>(
            "SELECT a.id FROM oauth_authorization a JOIN oauth_client c ON c.client_id = a.client_id WHERE c.client_name = @client",
            new { client });
        return (token, authorization);
    }

    private static (string Code, string? Field) ErrorField(McpReply reply)
    {
        var error = reply.Structured().GetProperty("error");
        return (error.GetProperty("code").GetString()!, error.TryGetProperty("field", out var field) ? field.GetString() : null);
    }

    private static string[] Names(JsonElement element) => [.. element.EnumerateObject().Select(property => property.Name)];
}
