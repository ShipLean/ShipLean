namespace ShipLean.Contracts.Design;

// A marked picture on a Feature. Url is "/api/attachments/{id}/content".
public sealed record MockupPictureDto(Guid Id, string Name, string Url);
