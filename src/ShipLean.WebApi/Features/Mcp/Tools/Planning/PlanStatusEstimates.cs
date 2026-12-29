using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Planning;

// How the plan's estimates held up. Only tasks with a measured number count; MedianStartK only those that gave a start.
public sealed record PlanStatusEstimates(
    [property: JsonPropertyName("measured_tasks")] int MeasuredTasks,
    [property: JsonPropertyName("median_actual_over_estimate")] decimal? MedianActualOverEstimate,
    [property: JsonPropertyName("tasks_over_estimate")] int TasksOverEstimate,
    [property: JsonPropertyName("tasks_over_100k")] int TasksOver100K,
    [property: JsonPropertyName("tasks_compacted")] int TasksCompacted,
    [property: JsonPropertyName("median_start_k")] int? MedianStartK)
{
    private const int LargeContextK = 100;

    public static PlanStatusEstimates From(IEnumerable<PlanStatusTask> tasks)
    {
        var measured = tasks.Where(task => task.ActualMeasured == true).ToList();
        var ratio = Median([.. measured.Select(task => Ratio(task.ActualK, task.EstimateK)).OfType<decimal>()]);
        var start = Median([.. measured.Select(task => (decimal?)task.ActualStartK).OfType<decimal>()]);
        return new PlanStatusEstimates(
            measured.Count,
            ratio is { } r ? OneDecimal(r) : null,
            measured.Count(task => task.ActualK > task.EstimateK),
            measured.Count(task => task.ActualK > LargeContextK),
            measured.Count(task => task.Compactions > 0),
            start is { } s ? (int)Math.Round(s, MidpointRounding.AwayFromZero) : null);
    }

    // Actual over estimate, unrounded; null when either is unknown or the estimate is 0.
    public static decimal? Ratio(int? actualK, int? estimateK)
        => actualK is { } actual && estimateK is > 0 ? (decimal)actual / estimateK.Value : null;

    public static decimal OneDecimal(decimal value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);

    private static decimal? Median(List<decimal> values)
    {
        values.Sort();
        return values.Count == 0 ? null : (values[(values.Count - 1) / 2] + values[values.Count / 2]) / 2;
    }
}
