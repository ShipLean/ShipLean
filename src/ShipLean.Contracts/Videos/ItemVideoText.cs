using System.Text;
using System.Text.RegularExpressions;
using ShipLean.Contracts.Errors;

namespace ShipLean.Contracts.Videos;

// YouTube's limits on a video's text (title, description, tags, language, playlist id), checked before anything is written, so a video is never refused by
// YouTube for its text.
public static partial class ItemVideoText
{
    public const int MaxTitleLength = 100;
    public const int MaxDescriptionBytes = 5000;

    // YouTube counts the tags together: each tag's characters, two more for a tag with a space (it is quoted), and a comma between tags.
    public const int MaxTagCharacters = 500;

    // thumbnails.set takes at most 2 MB.
    public const long MaxThumbnailBytes = 2 * 1024 * 1024;

    public static string Title(string? title)
    {
        var clean = (title ?? string.Empty).Trim();
        if (clean.Length == 0 || clean.Length > MaxTitleLength)
        {
            throw ApiException.Validation($"The title must be 1 to {MaxTitleLength} characters.", "title");
        }

        return HasRefused(clean) ? throw ApiException.Validation("The title can't hold < or >, or a line break.", "title") : clean;
    }

    public static string Description(string? description)
    {
        var clean = (description ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        if (Encoding.UTF8.GetByteCount(clean) > MaxDescriptionBytes)
        {
            throw ApiException.Validation($"The description must be at most {MaxDescriptionBytes} bytes of UTF-8.", "description");
        }

        return clean.Contains('<', StringComparison.Ordinal) || clean.Contains('>', StringComparison.Ordinal)
            ? throw ApiException.Validation("The description can't hold < or >.", "description")
            : clean;
    }

    // The attachment's name: the title with the characters a file name can't carry replaced, and .mp4.
    public static string FileName(string title)
    {
        var name = new StringBuilder(title.Length + 4);
        foreach (var c in title)
        {
            name.Append(c is '/' or '\\' or ':' or '*' or '?' or '"' or '|' ? '-' : c);
        }

        return $"{name.ToString().Trim().TrimEnd('.')}.mp4";
    }

    // Trimmed, blanks dropped, repeats (ignoring case) dropped; empty when none are left.
    public static IReadOnlyList<string> Tags(IReadOnlyList<string>? tags)
    {
        var clean = (tags ?? []).Select(tag => (tag ?? string.Empty).Trim()).Where(tag => tag.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (clean.Any(HasRefused) || clean.Any(tag => tag.Contains(',', StringComparison.Ordinal)))
        {
            throw ApiException.Validation("A tag can't hold <, >, a comma or a line break.", "tags");
        }

        var counted = clean.Sum(tag => tag.Length + (tag.Contains(' ', StringComparison.Ordinal) ? 2 : 0)) + Math.Max(0, clean.Count - 1);
        if (counted > MaxTagCharacters)
        {
            throw ApiException.Validation($"The tags come to {counted} characters; YouTube takes at most {MaxTagCharacters}, counting a comma between tags and quotes around a tag with a space.", "tags");
        }

        return clean;
    }

    // A BCP-47 language code such as en, th or pt-BR; null when none was given.
    public static string? Language(string? language)
    {
        var clean = language?.Trim();
        if (string.IsNullOrEmpty(clean))
        {
            return null;
        }

        return LanguagePattern().IsMatch(clean) ? clean : throw ApiException.Validation("The language must be a code such as en, th or pt-BR.", "language");
    }

    // A YouTube playlist id, as in the playlist's address after list=; null when none was given.
    public static string? PlaylistId(string? playlistId)
    {
        var clean = playlistId?.Trim();
        if (string.IsNullOrEmpty(clean))
        {
            return null;
        }

        return PlaylistPattern().IsMatch(clean)
            ? clean
            : throw ApiException.Validation("The playlist id is the part of the playlist's address after list=, such as PLrAXtmErZgOeiKm4sgNOknGvNjby9efdf.", "playlist_id");
    }

    // YouTube's id for the category; these are the categories an upload can be assigned to.
    public static string CategoryId(YouTubeCategory category) => category switch
    {
        YouTubeCategory.FilmAndAnimation => "1",
        YouTubeCategory.AutosAndVehicles => "2",
        YouTubeCategory.Music => "10",
        YouTubeCategory.PetsAndAnimals => "15",
        YouTubeCategory.Sports => "17",
        YouTubeCategory.TravelAndEvents => "19",
        YouTubeCategory.Gaming => "20",
        YouTubeCategory.PeopleAndBlogs => "22",
        YouTubeCategory.Comedy => "23",
        YouTubeCategory.Entertainment => "24",
        YouTubeCategory.NewsAndPolitics => "25",
        YouTubeCategory.HowtoAndStyle => "26",
        YouTubeCategory.Education => "27",
        YouTubeCategory.ScienceAndTechnology => "28",
        YouTubeCategory.NonprofitsAndActivism => "29",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
    };

    // The thumbnail's attachment: the video's file name (FileName's) without .mp4, then " thumbnail" and the image's extension.
    public static string ThumbnailFileName(string videoFileName, string contentType)
        => $"{(videoFileName.EndsWith(".mp4", StringComparison.Ordinal) ? videoFileName[..^4] : videoFileName)} thumbnail{(contentType == "image/png" ? ".png" : ".jpg")}";

    [GeneratedRegex("^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8}){0,2}$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LanguagePattern();

    [GeneratedRegex("^[A-Za-z0-9_-]{2,64}$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PlaylistPattern();

    private static bool HasRefused(string text) => text.Any(c => c is '<' or '>' || char.IsControl(c));
}
