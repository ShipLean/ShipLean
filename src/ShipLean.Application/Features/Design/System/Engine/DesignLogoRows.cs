using System.Text;
using ShipLean.Contracts.Design;

namespace ShipLean.Application.Features.Design;

internal static class DesignLogoRows
{
    private const string Prefix = "data:image/svg+xml;base64,";

    public static IReadOnlyList<DesignLogoDto> Build(DesignReadContext ctx)
        => [.. DesignManifestParser.LogoKeys.Where(ctx.Manifest.Logo.ContainsKey).Select(key =>
        {
            var path = ctx.Manifest.Logo[key];
            var text = ctx.Text(path);
            return new DesignLogoDto(key, path, text is null ? null : Prefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(text)));
        })];
}
