using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Prompts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Features.Mcp.Planning;
using ShipLean.WebApi.Features.Prompts;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Mcp.Planning.Guide;

// planning_guide: the guide or one part of it, and (with a project that has no retros) no lessons. Joel is a member of SHIP and not of PART; Kai is in no project, so he gets the built-ins whatever other tests arrange for Joel.
[TestFixture]
public class PlanningGuideTests : McpFixture
{
    protected override bool WithProbeTools => false;

    [Test]
    public async Task PlanningGuide_NoPart_ShouldReturnGuide()
    {
        var token = await TokenAsync(TestUser.Kai, ReadOnly);

        var reply = await CallToolAsync(token, "planning_guide");

        reply.IsToolError().ShouldBeFalse();
        reply.Structured().GetProperty("part").GetString().ShouldBe("guide");
        reply.Structured().GetProperty("markdown").GetString().ShouldBe(PlanGuide.Read(PlanGuidePart.Guide));
        reply.Structured().GetProperty("parts").EnumerateArray().Select(p => p.GetString()).ShouldBe(Enum.GetValues<PlanGuidePart>().Select(p => p.WireName()));
    }

    [Test]
    public async Task PlanningGuide_WhenClientReadsOnlyText_ShouldGiveTheSummaryThenTheMarkdownThenTheJson()
    {
        var token = await TokenAsync(TestUser.Kai, ReadOnly);

        var reply = await CallToolAsync(token, "planning_guide", """{"part":"work"}""");

        var texts = reply.Texts();
        texts.Count.ShouldBe(3);
        texts[0].ShouldBe("The work part of the planning guide; the Markdown follows.");
        texts[1].ShouldBe(PlanGuide.Read(PlanGuidePart.Work));
        reply.TextJson().GetProperty("markdown").GetString().ShouldBe(texts[1]);
    }

    [Test]
    public async Task PlanningGuide_EachPart_ShouldReturnThatFile()
    {
        var token = await TokenAsync(TestUser.Kai, ReadOnly);

        foreach (var part in Enum.GetValues<PlanGuidePart>())
        {
            var reply = await CallToolAsync(token, "planning_guide", $$"""{"part":"{{part.WireName()}}"}""");

            reply.IsToolError().ShouldBeFalse(part.ToString());
            reply.Structured().GetProperty("part").GetString().ShouldBe(part.WireName());
            reply.Structured().GetProperty("markdown").GetString().ShouldBe(PlanGuide.Read(part), part.ToString());
        }
    }

    [Test]
    public async Task PlanningGuide_UnknownPart_ShouldListParts()
    {
        var token = await TokenAsync(TestUser.Joel, ReadOnly);

        var reply = await CallToolAsync(token, "planning_guide", """{"part":"nope"}""");

        reply.IsToolError().ShouldBeTrue();
        var error = reply.Structured().GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe("validation");
        error.GetProperty("field").GetString().ShouldBe("part");
        error.GetProperty("message").GetString()!.ShouldContain("plan_reviewer");
    }

    [Test]
    public async Task PlanningGuide_ProjectWithoutRetros_ShouldHaveNoLessons()
    {
        var token = await TokenAsync(TestUser.Joel, ReadOnly);

        var reply = await CallToolAsync(token, "planning_guide", """{"project":"SHIP"}""");

        reply.IsToolError().ShouldBeFalse();
        reply.Structured().GetProperty("lessons").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task PlanningGuide_ProjectNotMember_ShouldBeNotFound()
    {
        var token = await TokenAsync(TestUser.Joel, ReadOnly);

        var reply = await CallToolAsync(token, "planning_guide", """{"project":"PART"}""");

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe("not_found");
    }

    // A project of the test's own, Joel its admin, with Design on and design review as given.
    private async Task<ArrangedProject> ArrangeAsync(bool designReview)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        await connection.ExecuteAsync("UPDATE project SET design_enabled = TRUE, design_review_enabled = @designReview WHERE id = @id", new { id = project.Id, designReview });
        return project;
    }

    private async Task<McpReply> GuideAsync(ArrangedProject project, string part)
        => await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "planning_guide", $$"""{"part":"{{part}}","project":"{{project.Key}}"}""");

    [Test]
    public async Task PlanningGuide_WhenDesignReviewOn_ShouldServeTheDesignPart()
    {
        var project = await ArrangeAsync(designReview: true);
        Host.ActAs(SeedIds.Users.Joel);
        using (var scope = Host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IPromptWrites>()
                .SaveAsync(project.Id, PromptKey.Design, new PromptSaveDto("# Our design guide\n", "Ours.", PromptVersionSource.Editor));
        }

        var reply = await GuideAsync(project, "design");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        reply.Structured().GetProperty("part").GetString().ShouldBe("design");
        reply.Structured().GetProperty("markdown").GetString().ShouldBe("# Our design guide\n");
        reply.Structured().GetProperty("parts").EnumerateArray().Select(p => p.GetString()).ShouldContain("design");
    }

    [Test]
    public async Task PlanningGuide_WhenDesignReviewOn_ShouldServeTheBuiltInDesignGuideUntilSaved()
    {
        var project = await ArrangeAsync(designReview: true);

        var reply = await GuideAsync(project, "design");

        reply.Structured().GetProperty("markdown").GetString().ShouldBe(PlanGuide.Read(PlanGuidePart.Design));
    }

    [Test]
    public async Task PlanningGuide_WhenDesignReviewOff_ShouldNotListTheDesignPart()
    {
        var project = await ArrangeAsync(designReview: false);

        var reply = await GuideAsync(project, "guide");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var parts = reply.Structured().GetProperty("parts").EnumerateArray().Select(p => p.GetString()).ToList();
        parts.ShouldNotContain("design");
        parts.ShouldContain("work");
    }

    [Test]
    public async Task PlanningGuide_WhenDesignReviewOff_ShouldRefuseTheDesignPart()
    {
        var project = await ArrangeAsync(designReview: false);

        var reply = await GuideAsync(project, "design");

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe("design_review_disabled");
    }

    [Test]
    public async Task PlanningGuide_WhenOff_ShouldLeaveTheDesignRowOutOfWork()
    {
        var off = await ArrangeAsync(designReview: false);
        var on = await ArrangeAsync(designReview: true);

        var withoutRow = (await GuideAsync(off, "work")).Structured().GetProperty("markdown").GetString()!;
        var withRow = (await GuideAsync(on, "work")).Structured().GetProperty("markdown").GetString()!;

        withoutRow.ShouldNotContain("| **Design** |");
        withoutRow.ShouldContain("| **Research** |");
        withRow.ShouldContain("| **Design** |");
        withRow.ShouldBe(PlanGuide.Read(PlanGuidePart.Work));
    }

    // The most recent project is set explicitly, so the shared database's other projects don't decide it.
    private async Task MakeRecentAsync(ArrangedProject project)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            "INSERT INTO user_preference (user_id, key, json) VALUES (@joel, 'recentProjects', @json::jsonb) ON CONFLICT (user_id, key) DO UPDATE SET json = EXCLUDED.json",
            new { joel = SeedIds.Users.Joel, json = $"[\"{project.Id}\"]" });
    }

    [Test]
    public async Task PlanningGuide_WhenMostRecentProjectHasDesignReviewOff_ShouldGateTheDesignPartWithNoProjectArgument()
    {
        var off = await ArrangeAsync(designReview: false);
        await MakeRecentAsync(off);
        var token = await TokenAsync(TestUser.Joel, ReadOnly);

        var refused = await CallToolAsync(token, "planning_guide", """{"part":"design"}""");
        var work = await CallToolAsync(token, "planning_guide", """{"part":"work"}""");

        refused.IsToolError().ShouldBeTrue();
        refused.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe("design_review_disabled");
        work.Structured().GetProperty("parts").EnumerateArray().Select(p => p.GetString()).ShouldNotContain("design");
        work.Structured().GetProperty("markdown").GetString()!.ShouldNotContain("| **Design** |");
    }

    [Test]
    public async Task PlanningGuide_WhenCallerIsInNoProject_ShouldListTheDesignPart()
    {
        var token = await TokenAsync(TestUser.Kai, ReadOnly);

        var reply = await CallToolAsync(token, "planning_guide", """{"part":"design"}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        reply.Structured().GetProperty("parts").EnumerateArray().Select(p => p.GetString()).ShouldContain("design");
    }
}
