using ShipLean.Contracts.Refs;

namespace ShipLean.Contracts.Design;

// One row of Design › Mock-ups: a Feature with at least one live marked file. Screens holds the first 8; LastAddedLabel is the short day of the newest marked file.
public sealed record DesignMockupFeatureDto(
    Guid Id,
    string Key,
    string Title,
    StateRef State,
    MockupLabel Label,
    int ScreenCount,
    int PageCount,
    string LastAddedLabel,
    IReadOnlyList<MockupScreenDto> Screens);
