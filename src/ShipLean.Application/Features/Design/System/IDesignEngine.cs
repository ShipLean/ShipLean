namespace ShipLean.Application.Features.Design;

// Pure: no I/O. ParseManifest never throws.
public interface IDesignEngine
{
    DesignManifestResult ParseManifest(string json);

    DesignReading Rate(DesignManifest manifest, DesignFiles files);
}
