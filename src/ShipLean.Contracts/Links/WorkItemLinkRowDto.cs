using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Contracts.Links;

// One live link to another work item, with the other item's key, title, type and state. Meeting is set when the other item is a meeting, the same
// shape WorkItemDto.Links uses (LinkDto.Meeting): its start, the label made in the viewer's zone, and its summary.
public sealed record WorkItemLinkRowDto(Guid Id, LinkType Type, Guid WorkItemId, string Key, string Title, TypeRef ItemType, StateRef State, LinkMeetingDto? Meeting = null);
