namespace ShipLean.Contracts.Inbox;

// Where a design mention lives: the design's file name and the root comment of its thread (the comment itself, or the one it
// replies to). The review page opens at /p/{projectKey}/design/mockups/{featureKey}?file={name}&comment={rootId}.
public sealed record InboxMentionDesignDto(string Name, Guid RootCommentId);
