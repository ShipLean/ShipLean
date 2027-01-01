using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace ShipLean.Application.Features.Findings.Intake;

// The one form of an installation (K1): lower case, host or host:port, without port 80 or 443, IPv6 in square brackets.
// Null when the text is not one.
internal static class FindingsInstallation
{
    private const int Longest = 255;

    // A web batch's installation is the host of its Origin header.
    public static string? FromOrigin(string? origin)
    {
        var scheme = origin?.IndexOf("://", StringComparison.Ordinal) ?? -1;
        return scheme > 0 && Uri.CheckSchemeName(origin![..scheme]) ? FromHost(origin[(scheme + 3)..]) : null;
    }

    public static string? FromHost(string? text)
    {
        if (string.IsNullOrEmpty(text) || text.Length > Longest || !FindingsText.IsStorable(text))
        {
            return null;
        }

        var value = text.ToLowerInvariant();
        var bracketed = value[0] == '[';
        var end = bracketed ? value.IndexOf(']', StringComparison.Ordinal) : value.IndexOf(':', StringComparison.Ordinal);
        if (bracketed)
        {
            return end < 0 ? null : WithPort(Ipv6(value[1..end]), value[(end + 1)..]);
        }

        if (end < 0)
        {
            return Host(value);
        }

        // More than one colon can only be an IPv6 address without a port.
        return end == value.LastIndexOf(':') ? WithPort(Host(value[..end]), value[end..]) : Ipv6(value);
    }

    private static string? Host(string host) => Uri.CheckHostName(host) == UriHostNameType.Unknown ? null : host;

    private static string? Ipv6(string address)
        => !address.Contains('%', StringComparison.Ordinal) && IPAddress.TryParse(address, out var parsed) && parsed.AddressFamily == AddressFamily.InterNetworkV6
            ? $"[{parsed}]"
            : null;

    // suffix is empty or ":port".
    private static string? WithPort(string? host, string suffix)
    {
        if (host is null || suffix.Length == 0)
        {
            return host;
        }

        if (suffix[0] != ':' || !ushort.TryParse(suffix.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port == 0)
        {
            return null;
        }

        return port is 80 or 443 ? host : string.Create(CultureInfo.InvariantCulture, $"{host}:{port}");
    }
}
