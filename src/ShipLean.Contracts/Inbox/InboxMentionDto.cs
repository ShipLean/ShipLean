namespace ShipLean.Contracts.Inbox;

// An open @mention on an Inbox row. Excerpt is the comment as plain text, at most InboxRules.ExcerptLength characters, cut
// on a word with "…". For a mention in a design comment, CommentId is the design comment's id and Design says where it is;
// it is null for a mention in an ordinary comment.
public sealed record InboxMentionDto(Guid MentionId, Guid CommentId, string Excerpt, InboxMentionDesignDto? Design = null);
