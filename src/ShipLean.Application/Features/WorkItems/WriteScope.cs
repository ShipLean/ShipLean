using Npgsql;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.WorkItems;

// One write's transaction: the connection, the moment it stamps on every row, where it came from (for a webhook write,
// which pull or merge request; for an agent, the tool; for an automation, the run and who it acts for), and the events it
// publishes once the transaction has committed.
internal sealed class WriteScope(NpgsqlConnection connection, NpgsqlTransaction transaction, DateTimeOffset at, WriteOptions options)
{
    public NpgsqlConnection Connection { get; } = connection;

    public NpgsqlTransaction Transaction { get; } = transaction;

    public DateTimeOffset At { get; } = at;

    public RevisionOrigin Origin { get; } = options.Origin;

    public string? Webhook { get; } = options.Webhook;

    public bool Bulk { get; } = options.Bulk;

    public AutomationActor? Automation { get; } = options.Automation;

    public Guid? AutomationRunId { get; } = options.AutomationRunId;

    // The MCP tool name a Feature status stamp records; null from the app.
    public string? Via { get; } = options.Via;

    // The estimate unit of each project this write has had to check.
    public IDictionary<Guid, EstimateUnit> Units { get; } = new Dictionary<Guid, EstimateUnit>();

    // Whether sprints are on, for each project this write has had to check.
    public IDictionary<Guid, bool> SprintsEnabled { get; } = new Dictionary<Guid, bool>();

    private readonly List<ProjectEvent> _events = [];

    public IReadOnlyList<ProjectEvent> Events => _events;

    public void Publish(IEnumerable<ProjectEvent> projectEvents) => _events.AddRange(projectEvents);
}
