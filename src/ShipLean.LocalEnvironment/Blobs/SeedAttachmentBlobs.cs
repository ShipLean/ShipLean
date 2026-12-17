using System.Text;
using ShipLean.Contracts.Blobs;

namespace ShipLean.LocalEnvironment.Blobs;

// The bytes behind db/seed/0010_attachments.sql and db/seed/0011_feature_editor_links.sql (the seed writes rows only). A test
// that downloads a seeded attachment, or reads a seeded link's preview image, pins a blob store and puts these into it; the
// attachment lengths match the rows' size_bytes.
public static class SeedAttachmentBlobs
{
    // The bytes behind db/seed/0016_ship_design.sql: SHIP-104's page and its stylesheet are text (in Contents, as text/html and text/css), the two
    // pictures are different small solid-colour PNGs (light and dark).
    public const string DesignPageKey = "seed/design/dashboard.html";

    public const string DesignStylesKey = "seed/design/dashboard.css";

    public const string DesignLightKey = "seed/design/dashboard-light.png";

    public const string DesignDarkKey = "seed/design/dashboard-dark.png";

    private static readonly byte[] DesignLight = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAQAAAAECAIAAAAmkwkpAAAAEUlEQVR4nGP4+v0XHDEQxwEAteAuYZK58wYAAAAASUVORK5CYII=");

    private static readonly byte[] DesignDark = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAQAAAAECAIAAAAmkwkpAAAAEElEQVR4nGMQkVKBIwbiOACEdAUhcliEQQAAAABJRU5ErkJggg==");

    public static readonly IReadOnlyDictionary<string, string> Contents = new Dictionary<string, string>
    {
        ["seed/attachments/wallet-scope.txt"] = "Card wallet scope notes.",
        ["seed/attachments/old-notes.txt"] = "Old notes: superseded",
        [DesignPageKey] = """<!doctype html><html><head><meta charset="utf-8"><title>Dashboard</title><link rel="stylesheet" href="dashboard.css"></head><body><h1 data-testid="mockup-seed-heading">Dashboard widgets</h1><img src="dashboard-light.png" alt="Dashboard"><script>document.body.dataset.scripted = 'yes';</script></body></html>""",
        [DesignStylesKey] = "body { font-family: sans-serif; background: #f5f7fa; color: #141a24; }",
    };

    // The seeded link's preview image (a 1x1 PNG) and favicon (an ICO header: the link image endpoint serves raster types only),
    // under the keys the link row names.
    public const string LinkPreviewImageKey = "seed/links/preview.png";

    public const string LinkFaviconKey = "seed/links/favicon.svg";

    private static readonly byte[] PreviewImage = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGNgYGD4DwABBAEAfbLI3wAAAABJRU5ErkJggg==");

    private static readonly byte[] Favicon = [0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x10, 0x10, 0x00, 0x00, 0x01, 0x00, 0x20, 0x00];

    public static async Task PutAllAsync(IBlobStore store, CancellationToken cancellationToken = default)
    {
        foreach (var (key, text) in Contents)
        {
            await PutAsync(store, key, Encoding.UTF8.GetBytes(text), ContentTypeOf(key), cancellationToken);
        }

        await PutAsync(store, DesignLightKey, DesignLight, "image/png", cancellationToken);
        await PutAsync(store, DesignDarkKey, DesignDark, "image/png", cancellationToken);
        await PutAsync(store, LinkPreviewImageKey, PreviewImage, "image/png", cancellationToken);
        await PutAsync(store, LinkFaviconKey, Favicon, "image/x-icon", cancellationToken);
    }

    // The length of one of the two seeded pictures, by its storage key.
    public static long PictureLength(string key) => key == DesignLightKey ? DesignLight.Length : DesignDark.Length;

    private static string ContentTypeOf(string key) => Path.GetExtension(key) switch
    {
        ".html" => "text/html",
        ".css" => "text/css",
        _ => "text/plain",
    };

    private static async Task PutAsync(IBlobStore store, string key, byte[] bytes, string contentType, CancellationToken cancellationToken)
    {
        await using var content = new MemoryStream(bytes);
        await store.PutAsync(key, content, contentType, cancellationToken);
    }
}
