using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.WorkItemDetails.Attachments;

// The marking rules (C3), shared by the Postgres and in-memory stores so both refuse the same things with the same words.
internal static class ScreenMockupRules
{
    public const string FeaturesOnly = "Only a Feature's files can be screen mock-ups.";

    public const string PicturesAndPages = "Only a picture or an HTML page can be a screen mock-up.";

    // Marking needs a Feature and a file MockupFiles.CanMark accepts.
    public static void RequireMarkable(bool isFeature, string name, string contentType)
    {
        if (!isFeature)
        {
            throw ApiException.Validation(FeaturesOnly);
        }

        if (!MockupFiles.CanMark(name, contentType))
        {
            throw ApiException.Validation(PicturesAndPages);
        }
    }

    // The mark a new row gets. An explicit true must pass RequireMarkable and an explicit false clears it. With no value the mark of the live file
    // it replaces is carried forward, but only while the new file can still carry it (a picture replaced by a zip is not a mock-up). A new name is unmarked.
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

        return previous && isFeature && MockupFiles.CanMark(name, contentType);
    }
}
