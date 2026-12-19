using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.DesignReview;

// What design_review returns: the review page's read (DesignReviewDto) without its Agent tab. Anchor names, quotes and snippets are the page's own text.
public sealed record DesignReviewResult(
    string? Project,
    string OpenUrl,
    DesignReviewFeatureDto Feature,
    DesignVersionDto Design,
    IReadOnlyList<DesignAskDto> Asks,
    IReadOnlyList<DesignAnswerDto> Answers,
    IReadOnlyList<DesignCommentDto> Comments) : McpResult(Project, OpenUrl);
