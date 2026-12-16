using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Meetings;

namespace ShipLean.Application.Features.Meetings;

// A meeting's source as stored (meeting.source: 'plaud', 'scribeworks' or 'other'), as sent (any case, such as "Plaud") and as a deep link to the original.
public static class MeetingSources
{
    private static readonly IReadOnlyDictionary<MeetingSource, string> Stored = new Dictionary<MeetingSource, string>
    {
        [MeetingSource.Plaud] = "plaud",
        [MeetingSource.ScribeWorks] = "scribeworks",
        [MeetingSource.Other] = "other",
    };

    // The values a caller can send, for the validation message: "plaud, scribeworks or other".
    private static readonly string Allowed = string.Join(", ", Stored.Values.SkipLast(1)) + " or " + Stored.Values.Last();

    // Plaud's web app opens a recording at /file/<id>; its MCP gives the ID with an "f_" prefix that the address leaves out (SHIP-2418 D10).
    private const string PlaudHost = "web.plaud.ai";
    private const string PlaudFilePath = "file/";
    private const string PlaudIdPrefix = "f_";

    // A ScribeWorks server opens a recording at /recordings/<id>, under the address in SHIPLEAN_SCRIBEWORKS_URL.
    private const string ScribeWorksRecordingPath = "recordings/";

    public static string ToStored(MeetingSource source) => Stored[source];

    public static MeetingSource? FromStored(string? stored) => stored is null ? null : Stored.Single(s => s.Value == stored).Key;

    // What a caller sent: null or blank is none; otherwise one of the values in any case, or a validation error naming them.
    public static MeetingSource? Parse(string? sent)
    {
        if (string.IsNullOrWhiteSpace(sent))
        {
            return null;
        }

        var value = sent.Trim();
        foreach (var (source, stored) in Stored)
        {
            if (string.Equals(stored, value, StringComparison.OrdinalIgnoreCase))
            {
                return source;
            }
        }

        throw ApiException.Validation($"The source must be {Allowed}, not {value}.", "source");
    }

    // The original meeting in its provider, when the provider has a deep link and the meeting has an external ID; otherwise null.
    // A scribeworks meeting links only when scribeWorksUrl (SHIPLEAN_SCRIBEWORKS_URL) is set, since every ScribeWorks server has its own address.
    public static string? ExternalUrl(MeetingSource? source, string? externalId, Uri? scribeWorksUrl)
    {
        if (externalId is null)
        {
            return null;
        }

        return source switch
        {
            MeetingSource.Plaud => Https(PlaudHost, PlaudFilePath + Uri.EscapeDataString(externalId.StartsWith(PlaudIdPrefix, StringComparison.Ordinal) ? externalId[PlaudIdPrefix.Length..] : externalId)),
            MeetingSource.ScribeWorks when scribeWorksUrl is not null => Under(scribeWorksUrl, ScribeWorksRecordingPath + Uri.EscapeDataString(externalId)),
            _ => null,
        };
    }

    private static string Https(string host, string path) => new UriBuilder(Uri.UriSchemeHttps, host) { Path = path }.Uri.AbsoluteUri;

    // The path under a server address that may carry a path prefix of its own (https://example.com/scribeworks/).
    private static string Under(Uri root, string path) => new UriBuilder(root) { Path = string.Join('/', root.AbsolutePath.TrimEnd('/'), path), Query = string.Empty, Fragment = string.Empty }.Uri.AbsoluteUri;
}
