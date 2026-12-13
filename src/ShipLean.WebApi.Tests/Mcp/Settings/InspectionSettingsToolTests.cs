using System.Text.Json;
using ShipLean.Contracts.Errors;

namespace ShipLean.WebApi.Tests.Mcp.Settings;

// The inspection section on an instance that has Inspection on.
[TestFixture]
public class InspectionSettingsToolTests : SettingsToolFixture
{
    protected override IReadOnlyDictionary<string, string?> HostSettings => new Dictionary<string, string?>
    {
        ["SHIPLEAN_INSPECTION"] = "on",
        ["SHIPLEAN_INSPECTION_STORE"] = "tempo-loki",
        ["SHIPLEAN_INSPECTION_TEMPO_URL"] = "http://127.0.0.1:9/tempo",
        ["SHIPLEAN_INSPECTION_LOKI_URL"] = "http://127.0.0.1:9/loki",
    };

    [Test]
    public async Task Inspection_WhenApplied_ShouldSaveAndKeepTheRest()
    {
        var project = await ProjectAsync();
        const string arguments = """{"inspection":{"enabled":true,"tenant_override":"team-a"}}""";
        var plan = await PlanAsync("update_project_settings", project, arguments);
        (await SettingsAsync(project, "inspection")).GetProperty("enabled").GetBoolean().ShouldBeFalse();

        await OkAsync("update_project_settings", project, arguments, plan: plan);

        var inspection = await SettingsAsync(project, "inspection");
        inspection.GetProperty("enabled").GetBoolean().ShouldBeTrue();
        inspection.GetProperty("tenant_override").GetString().ShouldBe("team-a");
        inspection.GetProperty("selector_override").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Inspection_WhenSelectorHasNoBraces_ShouldRefuseThePreview()
    {
        Error(await CallAsync("update_project_settings", await ProjectAsync(), """{"inspection":{"selector_override":"app=x"}}""")).Code.ShouldBe(ApiErrorCodes.Validation);
    }
}
