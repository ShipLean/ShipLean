namespace ShipLean.Application.Features.Timeline.Facts;

// One merged pull or merge request linked to the Feature or anything under it: when it merged, its address and the items it is linked to.
public sealed record TimelineMergeFact(DateTimeOffset At, string Url, IReadOnlyList<string> ItemKeys);
