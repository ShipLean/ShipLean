using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Users;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Auth.Proxy;

// The name starts as the identity provider's and is the user's to change; once changed, sign-in keeps it. The colour is the
// user's own (K10).
[TestFixture]
public class ProxyProfileTests : ApiFixture
{
    protected override IReadOnlyDictionary<string, string?> HostSettings => ProxyApiFixture.LiteralTokenSettings;

    protected override TestUser SignedInAs => TestUser.Priya;

    [Test]
    public async Task UpdateProfile_WhenProxyModeAndNameChanged_ShouldSave()
    {
        using var response = await Api.PutJsonAsync("api/me/profile", new { name = "A Different Name", avatarColour = "#16a089" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var me = await MeAsync();
        me.Name.ShouldBe("A Different Name");
        me.Initials.ShouldBe("AN");
    }

    [Test]
    public async Task SignIn_WhenNameWasEditedOnTheProfile_ShouldKeepTheEditedName()
    {
        using var response = await Api.PutJsonAsync("api/me/profile", new { name = "Priya Chosen", avatarColour = "#16a089" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var signedIn = await Host.Services.GetRequiredService<IUserDirectory>().FindOrCreateAsync(TestUser.Priya.Email!, "Provider Name");

        signedIn.Name.ShouldBe("Priya Chosen");
        (await MeAsync()).Name.ShouldBe("Priya Chosen");
    }

    // First: every other test here edits the name, and an edited name is kept.
    [Test]
    [Order(1)]
    public async Task SignIn_WhenOnlyColourWasSaved_ShouldStillTakeTheProviderName()
    {
        var before = await MeAsync();
        var colour = before.AvatarColour == "#16a089" ? "#7b4fc9" : "#16a089";
        using var response = await Api.PutJsonAsync("api/me/profile", new { name = before.Name, avatarColour = colour });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var signedIn = await Host.Services.GetRequiredService<IUserDirectory>().FindOrCreateAsync(TestUser.Priya.Email!, "Provider Name");

        signedIn.Name.ShouldBe("Provider Name");
    }

    [Test]
    public async Task UpdateProfile_WhenProxyModeAndOnlyColourChanged_ShouldSave()
    {
        var before = await MeAsync();
        var colour = before.AvatarColour == "#16a089" ? "#7b4fc9" : "#16a089";

        using var response = await Api.PutJsonAsync("api/me/profile", new { name = $" {before.Name} ", avatarColour = colour });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var after = await MeAsync();
        after.AvatarColour.ShouldBe(colour);
        after.Name.ShouldBe(before.Name);
    }

    private async Task<MeDto> MeAsync()
    {
        using var response = await Api.GetAsync("api/me");
        return (await response.Content.ReadFromJsonAsync<MeDto>(AuthClient.Json))!;
    }
}
