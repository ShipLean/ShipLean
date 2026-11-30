namespace ShipLean.AcceptanceTests.Lanes.Touch;

// Routes not yet mobile: screen id → the story that makes the whole route pass the touch rules on a phone.
// Delete your line once your route passes; a listed route that passes fails the sweep.
public static class TouchPendingRoutes
{
    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // SHIP-736
        // SHIP-733
        // SHIP-716
        // SHIP-722
        // SHIP-719
        // SHIP-723
        // SHIP-724
        // SHIP-725
        // SHIP-726
        // SHIP-727
        // SHIP-730
        // SHIP-728
        // SHIP-729
        // SHIP-732
        // SHIP-889
        // The conductor moves both to TouchRoutes.cs once SHIP-2345 and SHIP-2346 are merged, before wave 1.
        ["meetings"] = "SHIP-2353",
        ["meeting"] = "SHIP-2350",
    };
}
