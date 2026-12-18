namespace ShipLean.Application.Features.Design;

// TODO: replaced by the engine that parses design/design-system.json and rates it against the catalogue.
public sealed class PlaceholderDesignEngine : IDesignEngine
{
    public DesignManifestResult ParseManifest(string json) => throw new NotSupportedException();

    public DesignReading Rate(DesignManifest manifest, DesignFiles files) => throw new NotSupportedException();
}
