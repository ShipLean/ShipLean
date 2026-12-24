using System.Text.Json;
using System.Text.Json.Nodes;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// The JSON bodies of Cursor's Cloud Agents API: what goes out for a create and a run, and what comes back. Null optionals leave their
// key out, and an mcpServers entry carries only the keys of its transport form.
public static class CursorJson
{
    public static string SubTokenRequest(string email) => new JsonObject { ["forUserEmail"] = email }.ToJsonString();

    public static string AgentCreateRequest(CursorAgentCreate create)
    {
        var body = new JsonObject
        {
            ["agentId"] = create.AgentId,
            ["prompt"] = new JsonObject { ["text"] = create.PromptText },
        };
        if (create.Model is not null)
        {
            body["model"] = new JsonObject { ["id"] = create.Model };
        }

        if (create.Env is not null)
        {
            body["env"] = new JsonObject { ["type"] = create.Env.Type, ["name"] = create.Env.Name };
        }

        body["repos"] = new JsonArray([.. create.Repos.Select(RepoNode)]);
        body["mcpServers"] = new JsonArray([.. create.McpServers.Select(McpServerNode)]);
        body["autoCreatePR"] = create.AutoCreatePr;
        return body.ToJsonString();
    }

    public static string RunCreateRequest(CursorRunCreate create)
    {
        var body = new JsonObject { ["prompt"] = new JsonObject { ["text"] = create.Text } };
        if (create.Steer)
        {
            body["delivery"] = "steer";
        }

        return body.ToJsonString();
    }

    public static CursorSubToken ReadSubToken(string json)
    {
        var node = Parse(json);
        return new CursorSubToken(Required(node, "accessToken"), Value<DateTimeOffset>(node, "expiresAt"));
    }

    public static CursorAgentCreated ReadAgentCreated(string json)
    {
        var node = Parse(json);
        var agent = Object(node, "agent");
        var run = Object(node, "run");
        return new CursorAgentCreated(Required(agent, "id"), Required(run, "id"), agent["url"]?.GetValue<string>());
    }

    // A follow-up returns the new run under run.id. A steer that joined the running turn returns that run's id as runId.
    public static CursorRunCreated ReadRunCreated(string json)
    {
        var node = Parse(json);
        var id = node["run"]?["id"]?.GetValue<string>() ?? node["runId"]?.GetValue<string>();
        return new CursorRunCreated(id ?? throw new JsonException("The answer has no run id."));
    }

    public static CursorRun ReadRun(string json)
    {
        var node = Parse(json);
        return new CursorRun(Required(node, "status"), node["result"]?.GetValue<string>());
    }

    public static CursorUsage ReadUsage(string json)
    {
        var usage = Object(Parse(json), "totalUsage");
        return new CursorUsage(Value<long>(usage, "inputTokens"), Value<long>(usage, "outputTokens"), usage["costUsd"]?.GetValue<decimal>());
    }

    public static IReadOnlyList<CursorModel> ReadModels(string json)
        => [.. (Parse(json)["items"] as JsonArray ?? throw new JsonException("The models answer has no items list.")).Select(model => ReadModel(model))];

    // An SSE event's data is a JSON object with a text and, on a status event, a status.
    public static CursorRunEvent ReadRunEvent(SseMessage message)
    {
        var node = Parse(message.Data);
        return new CursorRunEvent(message.Event, node["text"]?.GetValue<string>(), node["status"]?.GetValue<string>(), message.Id);
    }

    private static CursorModel ReadModel(JsonNode? model)
        => model is null ? throw new JsonException("The models list has an empty entry.") : new CursorModel(Required(model, "id"), Required(model, "displayName"));

    private static JsonNode Object(JsonNode node, string key)
        => node[key] ?? throw new JsonException($"The answer has no {key}.");

    private static JsonObject RepoNode(CursorRepo repo)
    {
        var node = new JsonObject { ["url"] = repo.Url };
        if (repo.StartingRef is not null)
        {
            node["startingRef"] = repo.StartingRef;
        }

        return node;
    }

    private static JsonObject McpServerNode(CursorMcpServer server)
    {
        var node = new JsonObject { ["name"] = server.Name, ["type"] = server.Transport };
        if (server.Command is not null)
        {
            node["command"] = server.Command;
        }

        if (server.Args is not null)
        {
            node["args"] = new JsonArray([.. server.Args.Select(arg => (JsonNode?)JsonValue.Create(arg))]);
        }

        if (server.Env is not null)
        {
            node["env"] = Map(server.Env);
        }

        if (server.Url is not null)
        {
            node["url"] = server.Url;
        }

        if (server.Headers is not null)
        {
            node["headers"] = Map(server.Headers);
        }

        return node;
    }

    private static JsonObject Map(IReadOnlyDictionary<string, string> map)
    {
        var node = new JsonObject();
        foreach (var (key, value) in map)
        {
            node[key] = value;
        }

        return node;
    }

    private static JsonNode Parse(string json) => JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { MaxDepth = 16 }) ?? throw new JsonException("The answer is null.");

    private static string Required(JsonNode node, string key) => Value<string>(node, key);

    private static T Value<T>(JsonNode node, string key) => node[key] is { } value ? value.GetValue<T>() : throw new JsonException($"The answer has no {key}.");
}
