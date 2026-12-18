using ShipLean.Application.Features.Design;
using ShipLean.Contracts.Design;

namespace ShipLean.WebApi.Tests.Design.Reading;

// An engine of the test's own: the manifest is always Aurora's, unless Problem says otherwise.
public sealed class StubDesignEngine : IDesignEngine
{
    private static readonly string[] LogoKeys = ["mark", "mark-dark", "lockup-light", "lockup-dark", "mono", "favicon"];

    public string? Problem { get; set; }

    public string Tokens { get; set; } = "design/tokens.css";

    public int Rated { get; private set; }

    public DesignFiles? LastFiles { get; private set; }

    public DesignManifestResult ParseManifest(string json)
    {
        if (Problem is not null)
        {
            return new DesignManifestResult(null, Problem);
        }

        var logos = LogoKeys.ToDictionary(key => key, key => $"design/logo/{key}.svg");
        var manifest = new DesignManifest(
            "Aurora", 2, Tokens, new Dictionary<string, string>(), new Dictionary<string, IReadOnlyList<string>>(), logos,
            new Dictionary<string, IReadOnlyList<string>>(), []);
        return new DesignManifestResult(manifest, null);
    }

    public DesignReading Rate(DesignManifest manifest, DesignFiles files)
    {
        Rated++;
        LastFiles = files;
        return new DesignReading(
            manifest.Name, null, 2, 2, [], new DesignScalesDto([], [], [], []), null, null, [], [], manifest.Tokens, files.Texts[manifest.Tokens],
            "design/README.md", files.Texts.GetValueOrDefault("design/README.md"), []);
    }
}
