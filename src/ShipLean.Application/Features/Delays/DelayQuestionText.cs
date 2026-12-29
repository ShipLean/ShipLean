using ShipLean.Contracts.Delays;

namespace ShipLean.Application.Features.Delays;

// The question about one delay. Pure.
public static class DelayQuestionText
{
    private const int MaxTitle = 200;

    private const int MaxWaits = 3;

    // The words that say which delay a question is about. They hold nothing that changes as the Feature does, so the same delay is
    // found again.
    public static string Opening(string featureKey, FeatureDelayKind kind)
    {
        var waiting = kind switch
        {
            FeatureDelayKind.WaitingForMerge => "waiting for merge",
            FeatureDelayKind.BetweenTasks => "between tasks",
            FeatureDelayKind.Blocked => "blocked",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
        return $"{featureKey}, {waiting}: ";
    }

    public static string For(FeatureDelay delay)
    {
        var title = delay.FeatureTitle.Length <= MaxTitle ? delay.FeatureTitle : $"{delay.FeatureTitle[..MaxTitle]}…";
        var what = delay.Kind switch
        {
            FeatureDelayKind.WaitingForMerge => $"waited {delay.Label} for merge",
            FeatureDelayKind.BetweenTasks => $"waited {delay.Label} between tasks",
            _ => $"was blocked for {delay.Label}",
        };
        var share = (int)Math.Round(delay.ShareOfBuild * 100, MidpointRounding.AwayFromZero);
        var waits = delay.Waits.Take(MaxWaits).Select(Evidence).ToList();
        var longest = waits.Count == 1 ? "The longest wait was" : "The longest waits were";
        return $"{Opening(delay.FeatureKey, delay.Kind)}{title} {what}, {share}% of its build time. {longest} {Join(waits)}. Why?";
    }

    // A wait is shown by its pull request, or by its tasks when it has none.
    private static string Evidence(FeatureDelayWait wait)
    {
        var tasks = wait.ItemKeys.Count == 1 ? "task" : "tasks";
        var what = wait.PullRequestUrl is { } url
            ? $"pull request {url.TrimEnd('/').Split('/')[^1]}"
            : $"{tasks} {Join(wait.ItemKeys)}";
        return $"{what} ({wait.Label})";
    }

    // "a", "a and b", "a, b and c".
    private static string Join(IReadOnlyList<string> words)
        => words.Count < 2 ? string.Concat(words) : $"{string.Join(", ", words.Take(words.Count - 1))} and {words[^1]}";
}
