namespace ShipLean.Contracts.Views.Timeline;

// A length of time: hours to one decimal, and its label ("2.5 h", "1.3 days").
public sealed record TimelineSpanDto(double Hours, string Label);
