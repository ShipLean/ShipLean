namespace ShipLean.WebApi.Features.Mcp.Tools.Prompts;

// What save_prompt's preview seals into its plan (C4): the prompt's wire key, sha256 of the text (null when left out), of the files, of the
// names to remove and of the note, based_on (null = built-in), the built-in's hash then and took_in_built_in as sent.
// The apply call resends the arguments; any difference from these is refused, and another built-in by then is a conflict.
internal sealed record SavePromptPlan(string Prompt, string? TextHash, string FilesHash, string RemoveFilesHash, string NoteHash, int? BasedOn, string BuiltInHash, string? TookInBuiltIn = null);
