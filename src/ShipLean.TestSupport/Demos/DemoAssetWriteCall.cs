using ShipLean.Contracts.Demos.Assets;

namespace ShipLean.TestSupport.Demos;

// One call to FakeDemoAssetWrites: the method name, the project, the asset (null for Add), the fields it was given (null for Remove and Restore) and the file's name (null without a file).
public sealed record DemoAssetWriteCall(string Method, Guid ProjectId, Guid? AssetId, DemoAssetFields? Fields, string? FileName);
