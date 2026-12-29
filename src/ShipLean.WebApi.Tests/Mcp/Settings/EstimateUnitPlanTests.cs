using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.ProjectSettings;
using ShipLean.Contracts.Projects;

namespace ShipLean.WebApi.Tests.Mcp.Settings;

// What the settings tools hand to the save: an estimate unit only when the caller asked for one, so a plan never writes back the
// unit it read and undoes a switch committed since. The settings service is wrapped to see each change.
[TestFixture]
public class EstimateUnitPlanTests : SettingsToolFixture
{
    private const string Tool = "update_project_settings";

    private static readonly List<ProjectSettingsChange> Sent = [];

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices?.Invoke(services);
        services.AddScoped<IProjectSettings>(sp =>
        {
            var proxy = DispatchProxy.Create<IProjectSettings, RecordedSettings>();
            ((RecordedSettings)(object)proxy).Inner = sp.GetRequiredService<ProjectSettingsService>();
            return proxy;
        });
    };

    [SetUp]
    public void Forget() => Sent.Clear();

    [TestCase("""{"general":{"description":"Changed"}}""", null)]
    [TestCase("""{"sprints":{"velocity_window":5}}""", null)]
    [TestCase("""{"states":{"add":[{"type":"task","name":"Review","category":"inProgress"}]}}""", null)]
    [TestCase("""{"sprints":{"estimate_unit":"tokens"}}""", EstimateUnit.Tokens)]
    public async Task Update_WhenPlannedAndApplied_ShouldSendAUnitOnlyWhenAsked(string arguments, EstimateUnit? expected)
    {
        var project = await ProjectAsync();

        var plan = await PlanAsync(Tool, project, arguments);
        await OkAsync(Tool, project, arguments, plan: plan);

        Sent.Count.ShouldBeGreaterThanOrEqualTo(2);
        Sent.Select(c => c.Sprints.EstimateUnit).ShouldAllBe(unit => unit == expected);
    }

    public class RecordedSettings : DispatchProxy
    {
        public IProjectSettings Inner { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Sent.AddRange((args ?? []).OfType<ProjectSettingsChange>());
            return targetMethod!.Invoke(Inner, args);
        }
    }
}
