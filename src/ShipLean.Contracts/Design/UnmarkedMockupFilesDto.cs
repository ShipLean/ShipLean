namespace ShipLean.Contracts.Design;

// A Feature's live files that MockupFiles.CanMark accepts and that are not marked as screen mock-ups.
public sealed record UnmarkedMockupFilesDto(Guid Id, string Key, string Title, IReadOnlyList<string> Names);
