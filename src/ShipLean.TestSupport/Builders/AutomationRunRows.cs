using Dapper;
using Npgsql;

namespace ShipLean.TestSupport.Builders;

// Arranges one automation run on a work item with parameterised SQL and returns its id. Defaults: claimed now by Joel, phase
// starting, no session, held for 24 hours, depth 1; both states are the item's current one. An ended run has ended at its claim
// with the reason stayed.
public sealed class AutomationRunRows(Guid workItemId)
{
    private Guid _id = Guid.CreateVersion7();
    private string _status = "claimed";
    private string _phase = "starting";
    private Guid? _sessionId;
    private Guid? _fromStateId;
    private Guid? _toStateId;
    private Guid? _connectionId;
    private Guid? _parentRunId;
    private Guid _startedBy = SeedIds.Users.Joel;
    private string _transitionId = "transition";
    private string _prompt = "Do the work.";
    private int _chainDepth = 1;
    private DateTimeOffset? _claimedAt;
    private DateTimeOffset? _lockUntil;
    private DateTimeOffset? _settlingAt;
    private DateTimeOffset? _endedAt;
    private string? _endReason;
    private string? _block;
    private string? _closingKind;
    private string? _nextStateText;
    private Guid? _nextStateId;
    private string? _chainStopped;
    private string? _pendingCloseWebhook;

    public AutomationRunRows WithId(Guid id)
    {
        _id = id;
        return this;
    }

    // claimed | running | settling | ended
    public AutomationRunRows WithStatus(string status)
    {
        _status = status;
        return this;
    }

    // starting | working | waiting | finishing
    public AutomationRunRows WithPhase(string phase)
    {
        _phase = phase;
        return this;
    }

    public AutomationRunRows WithSession(Guid? sessionId)
    {
        _sessionId = sessionId;
        return this;
    }

    public AutomationRunRows WithStates(Guid fromStateId, Guid toStateId)
    {
        _fromStateId = fromStateId;
        _toStateId = toStateId;
        return this;
    }

    public AutomationRunRows WithTransition(string transitionId, string prompt)
    {
        _transitionId = transitionId;
        _prompt = prompt;
        return this;
    }

    public AutomationRunRows WithConnection(Guid? connectionId)
    {
        _connectionId = connectionId;
        return this;
    }

    public AutomationRunRows WithStartedBy(Guid userId)
    {
        _startedBy = userId;
        return this;
    }

    public AutomationRunRows WithChain(int depth, Guid? parentRunId = null, string? stopped = null)
    {
        _chainDepth = depth;
        _parentRunId = parentRunId;
        _chainStopped = stopped;
        return this;
    }

    // lock_until follows 24 hours later unless WithLockUntil says otherwise.
    public AutomationRunRows WithClaimedAt(DateTimeOffset claimedAt)
    {
        _claimedAt = claimedAt;
        return this;
    }

    public AutomationRunRows WithLockUntil(DateTimeOffset lockUntil)
    {
        _lockUntil = lockUntil;
        return this;
    }

    public AutomationRunRows WithSettlingAt(DateTimeOffset settlingAt)
    {
        _settlingAt = settlingAt;
        return this;
    }

    // Also sets the status to ended. reason: an AutomationEndReason in camelCase.
    public AutomationRunRows Ended(string reason = "stayed", DateTimeOffset? at = null)
    {
        _status = "ended";
        _endReason = reason;
        _endedAt = at;
        return this;
    }

    // An AgentStartBlock in camelCase.
    public AutomationRunRows WithBlock(string block)
    {
        _block = block;
        return this;
    }

    public AutomationRunRows WithClosing(string closingKind, string? nextStateText = null, Guid? nextStateId = null)
    {
        _closingKind = closingKind;
        _nextStateText = nextStateText;
        _nextStateId = nextStateId;
        return this;
    }

    public AutomationRunRows WithPendingClose(string webhook)
    {
        _pendingCloseWebhook = webhook;
        return this;
    }

    public async Task<Guid> InsertAsync(NpgsqlConnection connection)
    {
        var claimedAt = (_claimedAt ?? TimeProvider.System.GetUtcNow()).ToUniversalTime();
        var rows = await connection.ExecuteAsync(
            """
            INSERT INTO automation_run (id, project_id, work_item_id, transition_id, from_state_id, to_state_id, connection_id, prompt, started_by, parent_run_id,
                                        chain_depth, status, phase, session_id, claimed_at, lock_until, settling_at, ended_at, end_reason, block, closing_kind,
                                        next_state_text, next_state_id, chain_stopped, pending_close_webhook)
            SELECT @id, project_id, id, @transitionId, coalesce(@fromStateId, state_id), coalesce(@toStateId, state_id), @connectionId, @prompt, @startedBy, @parentRunId,
                   @chainDepth, @status, @phase, @sessionId, @claimedAt, @lockUntil, @settlingAt, @endedAt, @endReason, @block, @closingKind,
                   @nextStateText, @nextStateId, @chainStopped, @pendingCloseWebhook
            FROM work_item WHERE id = @workItemId
            """,
            new
            {
                id = _id,
                workItemId,
                transitionId = _transitionId,
                fromStateId = _fromStateId,
                toStateId = _toStateId,
                connectionId = _connectionId,
                prompt = _prompt,
                startedBy = _startedBy,
                parentRunId = _parentRunId,
                chainDepth = _chainDepth,
                status = _status,
                phase = _phase,
                sessionId = _sessionId,
                claimedAt,
                lockUntil = _lockUntil?.ToUniversalTime() ?? claimedAt.AddHours(24),
                settlingAt = _settlingAt?.ToUniversalTime(),
                endedAt = _status == "ended" ? _endedAt?.ToUniversalTime() ?? claimedAt : (DateTimeOffset?)null,
                endReason = _endReason,
                block = _block,
                closingKind = _closingKind,
                nextStateText = _nextStateText,
                nextStateId = _nextStateId,
                chainStopped = _chainStopped,
                pendingCloseWebhook = _pendingCloseWebhook,
            });
        return rows == 1 ? _id : throw new InvalidOperationException($"No work item {workItemId}.");
    }
}
