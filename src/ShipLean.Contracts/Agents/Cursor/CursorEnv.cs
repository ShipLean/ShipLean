namespace ShipLean.Contracts.Agents.Cursor;

// Where the agent runs. Type is "pool" with the pool's Name for a team's self-hosted pool; no CursorEnv runs on Cursor's cloud.
public sealed record CursorEnv(string Type, string Name);
