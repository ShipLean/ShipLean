namespace ShipLean.Contracts.DesignReview;

// Who resolved a comment, in which version, and when (a server label).
public sealed record DesignResolvedDto(string By, bool ByAgent, int InVersion, string Label);
