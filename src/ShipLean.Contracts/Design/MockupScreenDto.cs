namespace ShipLean.Contracts.Design;

// One screen: a light picture, with its dark partner when there is one (MockupScreens.Pair). Name is the light file's name.
public sealed record MockupScreenDto(string Name, MockupPictureDto Light, MockupPictureDto? Dark);
