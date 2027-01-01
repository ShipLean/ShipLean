namespace ShipLean.Contracts.Demos;

// Something a person should know about a delivered demo: a sentence, and the lines under it (none when the sentence says it all).
public sealed record DemoNoticeDto(string Text, IReadOnlyList<string> Lines);
