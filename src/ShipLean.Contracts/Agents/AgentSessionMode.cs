namespace ShipLean.Contracts.Agents;

// What an agent session does (agent_session.mode, D9): implement its item (open a PR), propose (read the repository
// read-only and answer with a proposal for a GitHub issue), demo (make a sprint demo video with the relay's demo tool profile and
// upload it), design (one live session per design, taking batches of answers and comments and uploading the next version), or
// ritual (a ritual's run: its subject is the ritual, not a work item, and the session log is the output).
// Stored lowercase: 'implement', 'propose', 'demo', 'design' or 'ritual'.
public enum AgentSessionMode
{
    Implement,
    Propose,
    Demo,
    Design,
    Ritual,
}
