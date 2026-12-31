namespace ShipLean.Contracts.Prompts;

// The rules a save checks, served with the page so the editor reads them instead of keeping its own copies (SHIP-2444).
public sealed record PromptRulesDto(int MaxNoteLength, bool NoteRequired, int MaxTextBytes, int MaxFiles, int MaxFileBytes, int MaxFileNameLength);
