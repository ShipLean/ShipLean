namespace ShipLean.Contracts.Demos;

// Whether the demo's agent could read the project's analytics, as chapters.json says it.
public static class DemoAnalytics
{
    // The analytics answered, with or without matching events.
    public const string Read = "read";

    // The environment text gives a way to read them, and every try failed.
    public const string Unreachable = "unreachable";

    // The environment text gives no way to read analytics.
    public const string NotSetUp = "notSetUp";

    // chapters.json said nothing (an older prompt, or a hand-made demo). Never a value of the file: only the usage event carries it.
    public const string NotReported = "notReported";

    // The values chapters.json may hold.
    public static readonly IReadOnlyList<string> Reported = [Read, Unreachable, NotSetUp];
}
