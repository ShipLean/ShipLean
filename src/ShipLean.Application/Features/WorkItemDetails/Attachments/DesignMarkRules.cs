using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.WorkItemDetails.Attachments;

// The design mark's rules (C8), shared by the Postgres and in-memory stores. A design is an HTML page on a Feature; the mark is independent of the screen mock-up mark.
internal static class DesignMarkRules
{
    public const string NotADesign = "Only an HTML page on a Feature can be a design to review.";

    public static void RequireMarkable(bool isFeature, string name, string contentType)
    {
        if (!isFeature || !AttachmentKinds.IsHtmlPage(name, contentType))
        {
            throw ApiException.NotADesign(NotADesign);
        }
    }

    // The mark a new row gets, as ScreenMockupRules.Resolve: explicit true must pass RequireMarkable, explicit false clears, null carries the replaced file's mark
    // while the new file can still carry it, and a new name is unmarked.
    public static bool Resolve(bool? requested, bool previous, bool isFeature, string name, string contentType)
    {
        if (requested is { } explicitMark)
        {
            if (explicitMark)
            {
                RequireMarkable(isFeature, name, contentType);
            }

            return explicitMark;
        }

        return previous && isFeature && AttachmentKinds.IsHtmlPage(name, contentType);
    }
}
