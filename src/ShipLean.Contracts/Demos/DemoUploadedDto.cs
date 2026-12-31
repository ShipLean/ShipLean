using System.Text.Json.Serialization;

namespace ShipLean.Contracts.Demos;

// A sprint's demo has SprintName; a Feature's has FeatureKey and FeatureTitle, which a sprint's reply leaves out.
public sealed record DemoUploadedDto(
    string? SprintName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FeatureKey,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FeatureTitle,
    Guid VideoAttachmentId,
    long VideoBytes,
    int Chapters,
    string OpenUrl);
