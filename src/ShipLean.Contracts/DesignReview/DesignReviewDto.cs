namespace ShipLean.Contracts.DesignReview;

// The one read of the review page. Agent is null when the project has no agent connection: the page then shows no Agent tab, no Send and no "Next batch".
public sealed record DesignReviewDto(
    DesignReviewFeatureDto Feature,
    DesignVersionDto Design,
    IReadOnlyList<DesignAskDto> Asks,
    IReadOnlyList<DesignAnswerDto> Answers,
    IReadOnlyList<DesignCommentDto> Comments,
    DesignAgentDto? Agent,
    string AgentName);
