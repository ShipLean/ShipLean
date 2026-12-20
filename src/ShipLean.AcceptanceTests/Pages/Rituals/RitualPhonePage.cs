using Npgsql;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Rituals;

// The Rituals screens as the member journey and the phone journey read them, and the agent set-up both arrange: a connection that is
// the project's default, and a repository, so a ritual can run and a run can wait for an answer.
public sealed class RitualPhonePage(IPage page)
{
    private const string SetProjectAgentSql =
        "UPDATE project SET agent_connection_id = @connectionId, repo_url = 'https://github.com/ShipLean/ShipLean.git', repo_base_branch = 'main' WHERE id = @projectId";

    private const string AddActivitySql =
        "INSERT INTO agent_activity (id, session_id, type, body, created_at) VALUES (@id, @sessionId, @type, @body, now())";

    public ILocator Rows => page.GetByTestId(RitualsTestIds.Row);

    public ILocator Row(string name) => Rows.Filter(new LocatorFilterOptions { Has = page.GetByTestId(RitualsTestIds.RowName).Filter(new LocatorFilterOptions { HasText = name }) });

    public ILocator RowName(string name) => page.GetByTestId(RitualsTestIds.RowName).Filter(new LocatorFilterOptions { HasText = name });

    public ILocator NewRitual => page.GetByTestId(RitualsTestIds.NewRitual);

    public ILocator Switch => page.GetByTestId(RitualsTestIds.RitualSwitch);

    public ILocator PageBody => page.GetByTestId(RitualsTestIds.PageBody);

    public ILocator RunNow => page.GetByTestId(RitualsTestIds.RunNow);

    public ILocator Edit => page.GetByTestId(RitualsTestIds.Edit);

    public ILocator RunRows => page.GetByTestId(RitualsTestIds.RunRow);

    public ILocator RunDue => page.GetByTestId(RitualsTestIds.RunDue);

    public ILocator Panel => page.GetByTestId(RitualsTestIds.RunPanel);

    public ILocator Question => page.GetByTestId(RitualsTestIds.RunQuestion);

    public ILocator ReplyText => page.GetByTestId(RitualsTestIds.RunReplyText);

    public ILocator ReplySend => page.GetByTestId(RitualsTestIds.RunReplySend);

    public ILocator Answered => page.GetByTestId(RitualsTestIds.RunAnswered);

    public ILocator Stop => page.GetByTestId(RitualsTestIds.RunStop);

    public ILocator StopConfirm => page.GetByTestId(RitualsTestIds.RunStopConfirm);

    public ILocator MenuMark => page.GetByTestId(RitualsTestIds.MenuMark);

    public ILocator Form => page.GetByTestId(RitualsTestIds.Form);

    public ILocator FormName => page.GetByTestId(RitualsTestIds.FormName);

    public ILocator FormError => page.GetByTestId(RitualsTestIds.FormError);

    public ILocator FormSave => page.GetByTestId(RitualsTestIds.FormSave);

    public ILocator Kind => page.GetByTestId(RitualsTestIds.ScheduleKind);

    public ILocator Days => page.GetByTestId(RitualsTestIds.ScheduleDay);

    public ILocator Time => page.GetByTestId(RitualsTestIds.ScheduleTime);

    public ILocator DayOfMonth => page.GetByTestId(RitualsTestIds.ScheduleDayOfMonth);

    public ILocator EveryHours => page.GetByTestId(RitualsTestIds.ScheduleEveryHours);

    public ILocator Cron => page.GetByTestId(RitualsTestIds.ScheduleCron);

    public static string ListPath(string projectKey) => $"/p/{projectKey}/rituals";

    public static string NewPath(string projectKey) => $"/p/{projectKey}/rituals/new";

    public static string EditPath(string projectKey, Guid ritualId) => $"/p/{projectKey}/rituals/{ritualId}/edit";

    // runId is the run opened in the page, as the address of a run carries it.
    public static string RitualPath(string projectKey, Guid ritualId, Guid? runId = null) =>
        $"/p/{projectKey}/rituals/{ritualId}" + (runId is { } run ? $"?run={run}" : "");

    public async Task OpenAsync(string path)
    {
        await page.GotoAsync(path);
    }

    // The touch rules (the route sweep's check) on the whole page as it is now.
    public Task<IReadOnlyList<string>> ViolationsAsync() => TouchRules.ViolationsAsync(page);

    // A connection that is the project's default and a repository, made with the builders and one UPDATE, as the item journeys do.
    public static async Task<Guid> ArrangeAgentAsync(string connectionString, Guid projectId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        var connectionId = await AgentSessionSeeds.InsertConnectionAsync(connection);
        await using var command = new NpgsqlCommand(SetProjectAgentSql, connection);
        command.Parameters.AddWithValue("connectionId", connectionId);
        command.Parameters.AddWithValue("projectId", projectId);
        await command.ExecuteNonQueryAsync();
        return connectionId;
    }

    // What the agent said in a session: type is elicitation (its question) or response (its closing message).
    public static async Task AddActivityAsync(string connectionString, Guid sessionId, string type, string body)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(AddActivitySql, connection);
        command.Parameters.AddWithValue("id", Guid.CreateVersion7());
        command.Parameters.AddWithValue("sessionId", sessionId);
        command.Parameters.AddWithValue("type", type);
        command.Parameters.AddWithValue("body", body);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task<T?> ScalarAsync<T>(string connectionString, string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        var result = await command.ExecuteScalarAsync();
        return result is null or DBNull ? default : (T)result;
    }
}
