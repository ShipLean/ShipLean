using ShipLean.Contracts.Demos;

namespace ShipLean.Application.Features.Demos.Prompt;

// What fills the placeholders that the sprint and Feature demo prompts both have.
public sealed record DemoPromptFacts(
    string UploadUrl,
    DateTimeOffset UploadExpiresAt,
    long MaxVideoBytes,
    string ItemKey,
    string Environment,
    DemoBrand Brand,
    DemoPromptAssets? Assets);
