namespace ShipLean.Contracts.Design;

public sealed record DesignCheckDto(string Id, string Name, DesignCheckState State, string Found, string? FixPrompt, string? StoryKey);
