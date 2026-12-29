using ShipLean.Core;

namespace ShipLean.Application.Features.InspectionMetrics.Cost;

// A token count as a short label, written as everywhere else (TokenFormat); "—" for no number.
public static class TokenLabel
{
    public const string None = "—";

    public static string Of(long? tokens) => tokens is { } count ? TokenFormat.Format(count) : None;
}
