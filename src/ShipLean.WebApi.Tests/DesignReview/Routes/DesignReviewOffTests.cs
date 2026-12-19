using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.AccessSweep;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Access;

namespace ShipLean.WebApi.Tests.DesignReview.Routes;

// SHIP has Design on; here its design review is turned off, so every review route, the anonymous upload included, answers design_review_disabled to a member.
[TestFixture]
public class DesignReviewOffTests : ApiFixture
{
    [OneTimeSetUp]
    public async Task TurnReviewOff()
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET design_review_enabled = false WHERE id = @id", new { id = SeedIds.Projects.Ship });
    }

    private static IEnumerable<TestCaseData> Rows() => SweepCalls.Cases(new DesignReviewSweepRows().Rows);

    [TestCaseSource(nameof(Rows))]
    public async Task Routes_WhenDesignReviewOff_ShouldRefuseWithDesignReviewDisabled(AccessSweepRow row)
    {
        using var response = await SweepCalls.SendAsync(Api, row);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.DesignReviewDisabled);
    }

    [Test]
    public async Task Upload_WhenDesignReviewOff_ShouldRefuseWithDesignReviewDisabled()
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var issued = await scope.ServiceProvider.GetRequiredService<ITransferTokens>().IssueAsync(
            new NewTransfer(TransferKind.DesignUpload, SeedIds.DesignReview.Feature, null, DesignReviewSweepRows.DesignName, "text/html", SeedIds.Users.Joel, null, "Web", TimeSpan.FromHours(24), Design: true));

        using var response = await Client.PutAsync($"api/uploads/design?token={Uri.EscapeDataString(issued.Token)}", new ByteArrayContent("<html></html>"u8.ToArray()));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.DesignReviewDisabled);
    }

    [Test]
    public async Task Upload_WhenTokenIsNotLive_ShouldBeNotFound()
    {
        using var response = await Client.PutAsync("api/uploads/design?token=nope", new ByteArrayContent("<html></html>"u8.ToArray()));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }
}
