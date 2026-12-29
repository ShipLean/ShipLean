namespace ShipLean.Contracts.Delays;

// ItemKey is the item that holds the questions.
public sealed record DelayQuestionsAsked(string ItemKey, IReadOnlyList<DelayQuestion> Questions);
