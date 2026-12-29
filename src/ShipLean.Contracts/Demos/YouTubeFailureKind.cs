namespace ShipLean.Contracts.Demos;

public enum YouTubeFailureKind
{
    Quota,
    Revoked,
    Rejected,
    Network,

    // YouTube has no such video. Only DeleteAsync and SetPrivacyAsync throw it.
    Missing,
}
