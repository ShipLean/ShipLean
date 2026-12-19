using System.Reflection;
using System.Text;

namespace ShipLean.WebApi.Features.DesignReview;

// The one inline <script> a review frame gets (C3): bridge.js, choices.js and annotate.js joined in that order inside one IIFE, so the two later files
// use `sl` from the first. Loaded from the embedded files once. The text is ASCII only, so it can be inserted into a page's bytes whatever the page's
// charset is, and it holds no closing script tag.
public static class DesignReviewScript
{
    public static readonly string[] Files = ["bridge.js", "choices.js", "annotate.js"];

    private const string ResourcePrefix = "design-review-frame/";
    private const string Open = "<script>(function () {\n'use strict';\n";
    private const string Close = "\n})();</script>";

    private static readonly Lazy<byte[]> TagBytes = new(() => Encoding.ASCII.GetBytes(Open + string.Join("\n", Files.Select(Read)) + Close));

    // The whole tag, <script> to </script>.
    public static ReadOnlySpan<byte> Tag() => TagBytes.Value;

    private static string Read(string file)
    {
        var name = ResourcePrefix + file;
        using var stream = typeof(DesignReviewScript).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The embedded file {name} is missing.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal);
    }
}
