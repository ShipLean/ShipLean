namespace ShipLean.Contracts.Demos;

// The sprint's big delays. Explained means a cause and a proposed change. Previous is the sprint before, or null.
public sealed record SprintDemoDelaySummary(
    int Total,
    int Explained,
    double WaitingHours,
    double BuildHours,
    SprintDemoDelaySummary.EarlierSprint? Previous)
{
    public sealed record EarlierSprint(string Sprint, int Total, int Explained, double WaitingHours, double BuildHours);
}
