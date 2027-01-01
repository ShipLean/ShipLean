namespace ShipLean.Contracts.Views.InspectionMetrics;

// The periods of a project with sprints off: weeks, Monday to Sunday. A week's id is made from its Monday, so it is the same period
// on every read and can sit in a link, and it can be told apart from a sprint's id.
public static class InspectionWeek
{
    public static DateOnly MondayOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    public static Guid IdOf(DateOnly monday) => new(monday.DayNumber, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    // True for the id IdOf makes for some Monday.
    public static bool IsId(Guid id)
    {
        var dayNumber = BitConverter.ToInt32(id.ToByteArray(), 0);
        return dayNumber >= 0 && dayNumber <= DateOnly.MaxValue.DayNumber
            && DateOnly.FromDayNumber(dayNumber) is { DayOfWeek: DayOfWeek.Monday } monday && IdOf(monday) == id;
    }
}
