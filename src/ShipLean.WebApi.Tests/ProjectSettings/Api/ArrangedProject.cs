using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;

namespace ShipLean.WebApi.Tests.ProjectSettings.Api;

// A project of its own for one test: five states per type (New, Active, Resolved, Closed, Removed), a Stories board whose
// "Doing" column maps the Story, Bug and Action Active states, and the given members.
internal sealed class ArrangedProject
{
    // Drawn keys are QAAA to QZZZ. No seeded project and no key written in a test is four letters starting with Q.
    public const int KeyCount = 26 * 26 * 26;

    private static int _drawn;

    private readonly Dictionary<(WorkItemTypeId Type, string Name), Guid> _states = [];

    private ArrangedProject(Guid id, string key)
    {
        Id = id;
        Key = key;
    }

    public Guid Id { get; }

    public string Key { get; }

    public Guid State(WorkItemTypeId type, string name) => _states[(type, name)];

    // A key no other project of the test run is given.
    public static Task<ArrangedProject> CreateAsync(NpgsqlConnection connection, params (Guid UserId, ProjectRole Role)[] members)
        => InsertAsync(connection, KeyOf(Interlocked.Increment(ref _drawn) - 1), members);

    // A key the test chooses, of two to four letters. Four letters starting with Q are refused: those are the drawn ones.
    public static async Task<ArrangedProject> CreateAsync(NpgsqlConnection connection, string key, params (Guid UserId, ProjectRole Role)[] members)
        => key is ['Q', _, _, _]
            ? throw new ArgumentException($"{key} is one of the keys drawn for other projects. Choose one that is not four letters starting with Q.", nameof(key))
            : await InsertAsync(connection, key, members);

    public static string KeyOf(int number)
        => number < KeyCount
            ? $"Q{(char)('A' + (number / 26 / 26))}{(char)('A' + (number / 26 % 26))}{(char)('A' + (number % 26))}"
            : throw new InvalidOperationException($"All {KeyCount} project keys of this test run are used. Give ArrangedProject a second first letter.");

    private static async Task<ArrangedProject> InsertAsync(NpgsqlConnection connection, string key, (Guid UserId, ProjectRole Role)[] members)
    {
        var id = Guid.NewGuid();
        var project = new ArrangedProject(id, key);
        await connection.ExecuteAsync("INSERT INTO project (id, key, name) VALUES (@id, @key, @name)", new { id, key, name = $"Project {key}" });
        foreach (var (userId, role) in members)
        {
            await connection.ExecuteAsync(
                "INSERT INTO project_member (id, project_id, user_id, role) VALUES (@id, @id2, @userId, @role)",
                new { id = Guid.NewGuid(), id2 = id, userId, role = role.ToString().ToLowerInvariant() });
        }

        (string Name, string Category)[] names = [("New", "proposed"), ("Active", "inProgress"), ("Resolved", "resolved"), ("Closed", "completed"), ("Removed", "removed")];
        foreach (var type in Enum.GetValues<WorkItemTypeId>())
        {
            for (var i = 0; i < names.Length; i++)
            {
                var stateId = Guid.NewGuid();
                project._states[(type, names[i].Name)] = stateId;
                await connection.ExecuteAsync(
                    "INSERT INTO state (id, project_id, type, name, category, sort_order) VALUES (@stateId, @id, @type, @name, @category, @order)",
                    new { stateId, id, type = type.ToString().ToLowerInvariant(), name = names[i].Name, category = names[i].Category, order = i + 1 });
            }
        }

        BoardColumnJson[] columns =
        [
            new("col-todo", "To do", null, false, "", [new(WorkItemTypeId.Story, project.State(WorkItemTypeId.Story, "New")), new(WorkItemTypeId.Bug, project.State(WorkItemTypeId.Bug, "New")), new(WorkItemTypeId.Action, project.State(WorkItemTypeId.Action, "New"))]),
            new("col-doing", "Doing", null, false, "", [new(WorkItemTypeId.Story, project.State(WorkItemTypeId.Story, "Active")), new(WorkItemTypeId.Bug, project.State(WorkItemTypeId.Bug, "Active")), new(WorkItemTypeId.Action, project.State(WorkItemTypeId.Action, "Active"))]),
        ];
        var settings = new BoardSettingsJson(
            columns, [new SwimlaneJson("lane-default", "Everything else", null, SwimlaneKind.Default, null)], [], [], [], new CardAnnotationsJson(false, false, false, false), null, []);
        await connection.ExecuteAsync(
            "INSERT INTO board (id, project_id, level, settings) VALUES (@boardId, @id, 'stories', @settings::jsonb)",
            new { boardId = Guid.NewGuid(), id, settings = JsonSerializer.Serialize(settings, PersistedJson.Options) });
        return project;
    }
}
