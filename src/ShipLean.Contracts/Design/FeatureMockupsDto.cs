using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Refs;

namespace ShipLean.Contracts.Design;

// One Feature's marked files. Pages are the HTML pages, oldest first; Screens are the pictures, paired by MockupScreens.Pair.
// LastAddedLabel is null when the Feature has no marked file.
public sealed record FeatureMockupsDto(
    Guid Id,
    string Key,
    string Title,
    StateRef State,
    MockupLabel Label,
    IReadOnlyList<MockupPageDto> Pages,
    IReadOnlyList<MockupScreenDto> Screens,
    string? LastAddedLabel,
    FeatureDemoLinkDto? Demo = null);
