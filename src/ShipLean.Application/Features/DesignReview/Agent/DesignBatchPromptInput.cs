namespace ShipLean.Application.Features.DesignReview.Agent;

public sealed record DesignBatchPromptInput(
    string DesignName, int Version, string? Message, DesignBatchItems Items, string DownloadUrl, string UploadUrl);
