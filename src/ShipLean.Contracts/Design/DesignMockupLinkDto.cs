namespace ShipLean.Contracts.Design;

// One design on a Feature's row of Design › Mock-ups: its file name, open design comments and asks still to answer.
public sealed record DesignMockupLinkDto(Guid Id, string Name, int OpenComments, int ToAnswer);
