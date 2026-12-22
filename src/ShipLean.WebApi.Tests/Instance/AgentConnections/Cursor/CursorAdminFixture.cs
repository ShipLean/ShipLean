using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.TestSupport.Cursor;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Logging;

namespace ShipLean.WebApi.Tests.Instance.AgentConnections.Cursor;

// The base of the Cursor connection admin tests: the host calls a FakeCursorApi that accepts every key until a test scripts a refusal.
// The fake is the class's one, so each test uses a key of its own and reads only the calls made with it.
public abstract class CursorAdminFixture : ApiFixture
{
    protected FakeCursorApi FakeCursor { get; } = new();

    // The host's logger, so a test can read every line the app wrote while it handled the key.
    protected RecordedLogs Logs { get; } = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.Replace(ServiceDescriptor.Singleton<ICursorAgentsApi>(FakeCursor));
        services.RemoveAll<ILoggerFactory>();
        services.AddSingleton<ILoggerFactory>(Logs);
    };

    [SetUp]
    public void AcceptEveryKey()
    {
        FakeCursor.Script(nameof(ICursorAgentsApi.ListModelsAsync), new List<CursorModel> { new("composer-2", "Composer 2"), new("auto", "Auto") });
        FakeCursor.Script(nameof(ICursorAgentsApi.MintSubTokenAsync), new CursorSubToken("sub_token_0001", DateTimeOffset.UnixEpoch));
    }

    protected const string DefaultKey = "key_0123456789abcdef";

    protected static string NewKey() => $"key_{Guid.NewGuid():N}";

    protected IReadOnlyList<CursorApiCall> CallsWith(string method, string key) => [.. FakeCursor.CallsTo(method).Where(c => c.Call.BearerToken == key)];

    protected static object Body(string name, string? key = DefaultKey, CursorConnectionSettings? settings = null, string type = AgentConnectionTypes.CursorCloud)
        => new { name, receiverUrl = "ignored", type, cursor = settings ?? new CursorConnectionSettings(), apiKey = key };
}
