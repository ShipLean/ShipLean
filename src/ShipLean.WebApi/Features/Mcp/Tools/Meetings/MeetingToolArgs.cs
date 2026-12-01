using System.Globalization;
using ShipLean.Contracts.Errors;

namespace ShipLean.WebApi.Features.Mcp.Tools.Meetings;

// Reads the ISO 8601 times the meeting tools take.
internal static class MeetingToolArgs
{
    public static DateTimeOffset? Time(string? text, string field)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed.ToUniversalTime()
            : throw ApiException.Validation($"{field} must be an ISO 8601 time, such as 2026-10-19T09:10:00Z.", field);
    }
}
