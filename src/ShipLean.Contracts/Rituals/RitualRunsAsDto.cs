namespace ShipLean.Contracts.Rituals;

// Who scheduled runs act as. Initials, AvatarColour and PhotoUrl are what a UserRef carries, for the avatar; they stay once the person left.
// IsMember is false once the person left the project: scheduled runs are blocked.
public sealed record RitualRunsAsDto(Guid Id, string Name, string Initials, string AvatarColour, string? PhotoUrl, bool IsMember, string SavedLabel);
