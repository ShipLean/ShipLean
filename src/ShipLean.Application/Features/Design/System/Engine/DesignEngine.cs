namespace ShipLean.Application.Features.Design;

public sealed class DesignEngine : IDesignEngine
{
    public DesignManifestResult ParseManifest(string json) => DesignManifestParser.Parse(json);

    public DesignReading Rate(DesignManifest manifest, DesignFiles files) => DesignRater.Rate(manifest, files);
}
