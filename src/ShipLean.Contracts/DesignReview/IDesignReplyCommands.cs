namespace ShipLean.Contracts.DesignReview;

// reply_to_design's write: an agent working a design over MCP answers its comments in the shape of the relay's reply block. Access first, then the gate; every id must be a comment on
// the design, and nothing is stored when one is not.
public interface IDesignReplyCommands
{
    Task<DesignRepliedDto> ReplyAsync(Guid projectId, string itemKey, string designName, DesignAgentReply reply, CancellationToken cancellationToken);
}
