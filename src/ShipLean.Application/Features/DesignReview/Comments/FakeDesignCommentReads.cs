using ShipLean.Contracts.DesignReview;

namespace ShipLean.Application.Features.DesignReview.Comments;

// TODO: reads the design's comments and replies from the database; the comments lane replaces this.
// One open comment with a reply from a person and one from the agent (a 500-character quote, long names), and one resolved by the agent.
public sealed class FakeDesignCommentReads : IDesignCommentReads
{
    private static readonly Guid FakeAttachment = new("5b0a0002-0000-4000-8000-000000000000");

    public static DesignCommentDto Open { get; } = new(
        new Guid("5b0a0002-0000-4000-8000-000000000001"), FakeAttachment, 1,
        new DesignAnchor("main > section.setup > div#opt-card.option-card:nth-of-type(2)", "Option card", 0, 500, new string('q', 500), "<div id=\"opt-card\" class=\"option-card\"><h3>Team workspace</h3></div>"),
        "The card says Team workspace but the next screen calls it a Project. Which is it, and can the button say the same word?",
        "Alexandra Featherstonehaugh-Smythe", false, "3h ago", true, null,
        [
            new DesignReplyDto(new Guid("5b0a0002-0000-4000-8000-000000000011"), "Project, everywhere. I will change the card.", "Joel Dickson", false, "2h ago", true),
            new DesignReplyDto(new Guid("5b0a0002-0000-4000-8000-000000000012"), "Changed the card and the button to Project.", "Design agent", true, "1h ago", false),
        ]);

    public static DesignCommentDto Settled { get; } = new(
        new Guid("5b0a0002-0000-4000-8000-000000000002"), FakeAttachment, 1,
        new DesignAnchor("main > h1", null, null, null, "Set up your workspace", "<h1>Set up your workspace</h1>"),
        "Use sentence case in the heading.", "Joel Dickson", false, "yesterday", true,
        new DesignResolvedDto("Design agent", true, 2, "1h ago"), []);

    public Task<IReadOnlyList<DesignCommentDto>> CommentsAsync(Guid featureId, string designName, CancellationToken cancellationToken)
    {
        IReadOnlyList<DesignCommentDto> comments = [Open, Settled];
        return Task.FromResult(comments);
    }
}
