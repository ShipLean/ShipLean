namespace ShipLean.Contracts.Retros.Decide;

public sealed record DecideAddLine(string Existing, int Covers)
{
    public RetroActionBody? Body { get; init; }
}
