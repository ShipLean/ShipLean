namespace ShipLean.Application.Storage;

// The rule a file name must meet before it is stored, for a caller that makes a link for the file before it arrives. The same rule every upload applies.
public static class StoredFileNames
{
    // The name as it will be stored: its last path segment, trimmed. Throws ApiException.Validation on field when an upload would refuse it.
    public static string Require(string? name, string field) => AttachmentFiles.RequireName(name, field);
}
