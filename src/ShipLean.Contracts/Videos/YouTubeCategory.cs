namespace ShipLean.Contracts.Videos;

// The YouTube video categories an upload can be put in, by the names publish_video takes (camelCase on the wire). ItemVideoText.CategoryId gives YouTube's id.
public enum YouTubeCategory
{
    FilmAndAnimation,
    AutosAndVehicles,
    Music,
    PetsAndAnimals,
    Sports,
    TravelAndEvents,
    Gaming,
    PeopleAndBlogs,
    Comedy,
    Entertainment,
    NewsAndPolitics,
    HowtoAndStyle,
    Education,
    ScienceAndTechnology,
    NonprofitsAndActivism,
}
