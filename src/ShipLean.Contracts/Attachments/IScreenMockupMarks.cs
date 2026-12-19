namespace ShipLean.Contracts.Attachments;

// Marks or unmarks several files of one work item by name, for MCP. screenMockup and design are each null to leave that mark alone. The caller has already checked access. Each name is done separately:
// a name with no live file reports Error "not_found", a refusal reports its validation message, and the rest are still applied.
public interface IScreenMockupMarks
{
    Task<IReadOnlyList<ScreenMockupMarkResult>> SetAsync(Guid workItemId, IReadOnlyList<string> names, bool? screenMockup, CancellationToken cancellationToken = default, bool? design = null);
}
