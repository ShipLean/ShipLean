namespace ShipLean.Application.Features.AgentDispatch.Automations;

// When a state named by an agent may start the next automation. A person's move starts a new chain.
public static class AutomationChain
{
    private const int MostInARow = 3;

    // Limit and Repeat are chain_stopped in automation_run: the item still moves, and no agent starts.
    public enum Verdict
    {
        Allowed,
        Limit,
        Repeat,
    }

    // depth is the chain_depth of the run that just ended; sameTransition says the next run would be that run's transition again.
    public static Verdict Check(int depth, bool sameTransition)
    {
        if (depth >= MostInARow)
        {
            return Verdict.Limit;
        }
        return sameTransition ? Verdict.Repeat : Verdict.Allowed;
    }
}
