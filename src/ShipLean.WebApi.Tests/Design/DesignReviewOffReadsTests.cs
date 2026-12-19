using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.Design;

// Design pages while design review is off, or while Design is off with review left on: nothing about designs shows in the mock-ups reads (C8, AC 1), each on a project of the test's own.
[TestFixture]
public class DesignReviewOffReadsTests : ApiFixture
{
    private async Task<ArrangedProject> ArrangeAsync(bool design, bool review)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        await connection.ExecuteAsync("UPDATE project SET design_enabled = @design, design_review_enabled = @review WHERE id = @id", new { design, review, id = project.Id });
        return project;
    }

    // A Feature with one HTML page marked as given; returns its key and the page's id.
    private async Task<(string Key, Guid Page)> FeatureWithPageAsync(ArrangedProject project, bool screenMockup, bool design)
    {
        await using var connection = await OpenDatabaseAsync();
        var item = await new WorkItemBuilder(project.Id).WithType("feature").WithTitle("Design page").InsertAsync(connection);
        var page = Guid.NewGuid();
        await connection.ExecuteAsync(
            "INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, screen_mockup, design) VALUES (@page, @item, 'page.html', 'text/html', 10, 'ref', @screenMockup, @design)",
            new { page, item, screenMockup, design });
        return (await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @item", new { item }), page);
    }

    private static string Url(ArrangedProject project, string? key = null) => $"api/projects/{project.Id}/design/mockups{(key is null ? "" : "/" + key)}";

    [Test]
    public async Task DesignMockups_WhenReviewOff_ShouldNotListOrBadgeADesign()
    {
        var project = await ArrangeAsync(design: true, review: false);
        var designOnly = await FeatureWithPageAsync(project, screenMockup: false, design: true);
        var both = await FeatureWithPageAsync(project, screenMockup: true, design: true);

        var list = await Api.GetAsync<DesignMockupsDto>(Url(project));
        var feature = await Api.GetAsync<FeatureMockupsDto>(Url(project, both.Key));
        using var scope = Host.Services.CreateScope();
        var unmarked = await scope.ServiceProvider.GetRequiredService<IDesignMockupReads>().UnmarkedAsync(project.Id);

        list.Features.Select(f => f.Key).ShouldBe([both.Key]);
        list.Features.Single().DesignCount.ShouldBe(0);
        var page = feature.Pages.ShouldHaveSingleItem();
        (page.Design, page.OpenComments).ShouldBe((false, 0));
        unmarked.Single(f => f.Key == designOnly.Key).Names.ShouldBe(["page.html"]);
    }

    [Test]
    public async Task DesignReview_WhenDesignTurnedOffWithReviewSaved_ShouldBeInertEverywhere()
    {
        var project = await ArrangeAsync(design: false, review: true);
        var designOnly = await FeatureWithPageAsync(project, screenMockup: false, design: true);
        using var settings = await Api.GetAsync($"api/projects/{project.Id}/settings");
        using var mark = await Api.PostJsonAsync($"api/attachments/{designOnly.Page}/design", new DesignMarkRequest(true));
        using var list = await Api.GetAsync(Url(project));

        (await settings.Content.ReadAsStringAsync()).ShouldContain("\"designReviewEnabled\":true");
        (await ApiClient.ReadApiErrorAsync(mark, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.DesignReviewDisabled);
        (await ApiClient.ReadApiErrorAsync(list, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.DesignDisabled);
    }
}
