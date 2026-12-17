namespace ShipLean.Contracts.Attachments;

// One name's outcome from IScreenMockupMarks.SetAsync: the new mark, or Error ("not_found", or the validation message). Not a wire shape.
public sealed record ScreenMockupMarkResult(string Name, bool? ScreenMockup, string? Error);
