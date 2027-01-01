using System.Text.Json.Serialization;
using ShipLean.Contracts.Projects;

namespace ShipLean.WebApi.Features.ProjectSettings;

// The General section of the body. The agent fields and the holiday country tell a field left out of the JSON (the saved value stays) from an
// explicit null or blank (it is cleared): the serializer only calls a setter for a field that is in the body.
[method: JsonConstructor]
public sealed record ProjectGeneralRequest(string? Key, string Name, string Description, IReadOnlyList<int> WorkingDays)
{
    private ProvidedAgentFields _provided = ProvidedAgentFields.None;

    public ProjectGeneralRequest(
        string? key, string name, string description, IReadOnlyList<int> workingDays, Guid? agentConnectionId, string? repoUrl = null, string? repoBaseBranch = null, string? holidayCountry = null)
        : this(key, name, description, workingDays)
    {
        AgentConnectionId = agentConnectionId;
        RepoUrl = repoUrl;
        RepoBaseBranch = repoBaseBranch;
        HolidayCountry = holidayCountry;
    }

    public Guid? AgentConnectionId
    {
        get;
        init
        {
            field = value;
            _provided |= ProvidedAgentFields.Connection;
        }
    }

    public string? RepoUrl
    {
        get;
        init
        {
            field = value;
            _provided |= ProvidedAgentFields.RepoUrl;
        }
    }

    public string? RepoBaseBranch
    {
        get;
        init
        {
            field = value;
            _provided |= ProvidedAgentFields.RepoBaseBranch;
        }
    }

    public string? HolidayCountry
    {
        get;
        init
        {
            field = value;
            _provided |= ProvidedAgentFields.HolidayCountry;
        }
    }

    // Null (or left out) keeps the saved weights; the service refuses anything but the four severities 1 to 4 with positive weights.
    public IReadOnlyDictionary<int, int>? BugSeverityWeights { get; init; }

    // Null (or left out) keeps the saved Meetings switch.
    public bool? MeetingsEnabled { get; init; }

    // Null (or left out) keeps the saved Design switch.
    public bool? DesignEnabled { get; init; }

    // Null (or left out) keeps the saved design review switch. It can only be turned on while Design is on.
    public bool? DesignReviewEnabled { get; init; }

    // Null (or left out) keeps the saved Rituals switch. Turning it on needs a live agent connection.
    public bool? RitualsEnabled { get; init; }

    // Null (or left out) keeps the saved sprints switch.
    public bool? SprintsEnabled { get; init; }

    // Null (or left out) keeps the saved Findings switch.
    public bool? FindingsEnabled { get; init; }

    // Null (or left out, or blank) keeps the saved Findings app name.
    public string? FindingsAppName { get; init; }

    // Null (or left out) keeps the saved UI source folders; an empty list clears them.
    public IReadOnlyList<string>? UiSourceFolders { get; init; }

    [JsonIgnore]
    public ProvidedAgentFields Provided => _provided;
}
