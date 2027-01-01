using ShipLean.Contracts.Demos;

namespace ShipLean.Application.Features.Demos.Feature.Reads;

// The words of the Demo page's band, one method a state. Pure.
internal static class FeatureDemoBands
{
    public const string BeforeReopenHeadline = "This demo is from before the Feature was reopened.";

    private const string MakeDetail = "An agent starts a copy of the project with sample data, films what this Feature changed and uploads the video here.";

    public static FeatureDemoBandDto NotFinished() => new(FeatureDemoEligibility.NotFinishedMessage, "A demo is a short video of what the Feature changed.");

    // blocked: why it can't be asked for, said in place of what would happen.
    public static FeatureDemoBandDto None(string title, string? blocked) => new($"Make a demo of {title}.", blocked ?? MakeDetail);

    public static FeatureDemoBandDto Requested(string? requestedBy) => new("The demo is requested.", requestedBy);

    public static FeatureDemoBandDto Working(string? requestedBy) => new("An agent is making the demo.", requestedBy);

    public static FeatureDemoBandDto Ready(string title, string? deliveredLabel) => new($"The demo for {title} is ready.", deliveredLabel);

    public static FeatureDemoBandDto FinishedAgain(string? deliveredLabel) => new(BeforeReopenHeadline, deliveredLabel);

    // Reopened after its demo: deliveredDay has no time.
    public static FeatureDemoBandDto Reopened(string? deliveredDay)
    {
        const string Remake = "Finish the Feature again to remake it.";
        return new(BeforeReopenHeadline, deliveredDay is null ? Remake : $"Delivered {deliveredDay}. {Remake}");
    }

    // A stored waiting text or refusal: its first sentence is the headline.
    public static FeatureDemoBandDto Blocked(string message)
    {
        var end = message.IndexOf(". ", StringComparison.Ordinal);
        return end < 0 ? new(message, null) : new(message[..(end + 1)], message[(end + 2)..]);
    }

    // said: ShipLean's sentence and the agent's words, when the message quotes them.
    public static FeatureDemoBandDto Failed(string message, SprintDemoAgentSaidDto? said)
        => said is null ? new(message, null) : new(said.Message, $"It said: “{said.Text}”");
}
