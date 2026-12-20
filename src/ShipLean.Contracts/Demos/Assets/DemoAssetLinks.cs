namespace ShipLean.Contracts.Demos.Assets;

// The two anonymous link routes and the name a downloaded file gets in an agent's shell.
public static class DemoAssetLinks
{
    private const int MaxExtensionLength = 12;

    public static string Download(string baseUrl, string token)
        => $"{baseUrl.TrimEnd('/')}/api/downloads/demo-asset?token={Uri.EscapeDataString(token)}";

    public static string Upload(string baseUrl, string token)
        => $"{baseUrl.TrimEnd('/')}/api/uploads/demo-asset?token={Uri.EscapeDataString(token)}";

    // "asset-2.mp3". Never repeats the person's file name: it keeps the extension, in lower case, when that is 1 to 12 letters or digits (so ".safetensors" is kept), and uses .bin otherwise.
    public static string LocalName(int number, string fileName)
        => $"asset-{number}{ExtensionOf(fileName)}";

    private static string ExtensionOf(string fileName)
    {
        var dot = fileName.LastIndexOf('.');
        var extension = dot < 0 ? string.Empty : fileName[(dot + 1)..];
        return extension.Length is >= 1 and <= MaxExtensionLength && extension.All(char.IsAsciiLetterOrDigit)
            ? $".{extension.ToLowerInvariant()}"
            : ".bin";
    }
}
