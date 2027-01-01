using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using ShipLean.Application.Storage;
using ShipLean.Backups;
using ShipLean.Contracts.Blobs;

namespace ShipLean.Application.Features.Backups.Cli;

// Where restore-blobs puts attachments: the blob store that SHIPLEAN_BLOB_* select.
public sealed class ShipLeanFileTarget : IBackupFileTarget, IAsyncDisposable
{
    private readonly IHost _host;
    private readonly IBlobStore _store;

    private ShipLeanFileTarget(IHost host)
    {
        _host = host;
        _store = host.Services.GetRequiredService<IBlobStore>();
    }

    // Only the blob store: the host is never started. Bad settings throw here, and their messages name the setting, not
    // its value.
    public static ShipLeanFileTarget Open(IConfiguration configuration)
    {
        CheckDbConnection(configuration);
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { ContentRootPath = AppContext.BaseDirectory });
        builder.Configuration.AddConfiguration(configuration);
        new BlobStoreServices().AddServices(builder.Services, builder.Configuration);
        var host = builder.Build();
        try
        {
            return new ShipLeanFileTarget(host);
        }
        catch
        {
            host.Dispose();
            throw;
        }
    }

    // Npgsql's message for a malformed string can repeat part of the password, so it is replaced, not wrapped. The
    // setting is only read when no S3 connection is set, as in BlobStoreChoice.
    private static void CheckDbConnection(IConfiguration configuration)
    {
        var value = configuration[BlobStoreServices.DbConnectionKey];
        if (!string.IsNullOrWhiteSpace(configuration[BlobStoreServices.S3ConnectionKey]) || string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        try
        {
            _ = new NpgsqlConnectionStringBuilder(value);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException($"{BlobStoreServices.DbConnectionKey} is not a valid connection string.");
        }
    }

    public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken)
        => _store.ExistsAsync(key, cancellationToken);

    public Task PutAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
        => _store.PutAsync(key, content, contentType, cancellationToken);

    // Disposes the store with the host.
    public async ValueTask DisposeAsync()
    {
        if (_host is IAsyncDisposable host)
        {
            await host.DisposeAsync();
        }
        else
        {
            _host.Dispose();
        }
    }
}
