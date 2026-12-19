namespace ShipLean.Contracts.Agents;

// What an agent session does (agent_session.mode, D9): implement its item (open a PR), propose (read the repository
// read-only and answer with a proposal for a GitHub issue), demo (make a sprint demo video with the relay's demo tool profile and
// upload it), or design (one live session per design, taking batches of answers and comments and uploading the next version).
// Stored lowercase: 'implement', 'propose', 'demo' or 'design'.
public enum AgentSessionMode
{
    Implement,
    Propose,
    Demo,
    Design,
}
