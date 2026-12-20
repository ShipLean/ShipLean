namespace ShipLean.Application.Features.Rituals.Views;

// One ritual for its own page: who saved it, whether they are still a member, which connection it uses and how many runs it has had.
internal sealed record RitualDetailRow(
    Guid Id,
    string Name,
    string Prompt,
    string Cron,
    bool Enabled,
    DateTimeOffset? NextDueAt,
    Guid SavedById,
    string SavedByName,
    string SavedByInitials,
    string SavedByColour,
    string? SavedByPhotoUrl,
    bool SavedByIsMember,
    DateTimeOffset SavedAt,
    string? OwnConnectionName,
    string? ProjectConnectionName,
    int RunCount,
    DateTimeOffset? FirstRunAt);
