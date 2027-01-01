using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.WebApi.Tests.Demos;

// Where a demo's measure comes from: the field, the description or neither. The field is saved through the real store, so the readers
// see what the store writes.
internal static class DemoMeasures
{
    public const string FieldOnly = "field only";
    public const string DescriptionOnly = "description only";
    public const string Both = "both";
    public const string SuggestedOnly = "SW-10: to confirm, then a suggestion";
    public const string UsageToConfirm = "SW-1364: usage measure to confirm";
    public const string Neither = "neither";

    public const string FieldLine = "Reports run · today 0 a week · target 6 a week · by 30 Nov 2026 · from the reports table";

    private const string Why = "Finance asks by hand.";

    public static readonly FeatureMeasure Field = new("Reports run", "0 a week", "6 a week", "30 Nov 2026", "the reports table", null);

    public static (string Description, FeatureMeasure? Measure, string? Expected) Case(string name) => name switch
    {
        FieldOnly => (Described(null), Field, FieldLine),
        DescriptionOnly => (Described("Requests a week."), null, "Requests a week."),
        Both => (Described("Requests a week."), Field, FieldLine),
        SuggestedOnly => (Described("To confirm. Suggested: decks presented a week."), null, null),
        UsageToConfirm => (Described("Videos made a week. Usage measure to confirm."), null, null),
        Neither => (Described(null), null, null),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown case."),
    };

    public static string ExpectedWhy => Why;

    public static async Task SaveAsync(IServiceProvider services, Guid featureId, FeatureMeasure? measure)
    {
        if (measure is null)
        {
            return;
        }
        using var scope = services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IWorkItemStore>();
        var stored = await store.GetAsync(featureId);
        await store.PatchAsync(featureId, new WorkItemPatch(stored.Revision, new WorkItemChanges { Measure = new FieldSet<FeatureMeasure?>(measure) }), WriteOptions.User);
    }

    private static string Described(string? measure)
        => measure is null ? $"## Why\n\n{Why}" : $"## Why\n\n{Why}\n\n- **Measure:** {measure}\n\n## Plan\n\nBuild it.";
}
