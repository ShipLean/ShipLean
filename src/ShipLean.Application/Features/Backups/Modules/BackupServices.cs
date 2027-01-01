using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Database;
using ShipLean.Application.Features.Backups.Package;
using ShipLean.Backups;
using ShipLean.Contracts;

namespace ShipLean.Application.Features.Backups.Modules;

// The backup package over ShipLean's settings, run log, attachments and usage events, with runs in this process. Test
// hosts remove its schedule (HostProfiles) and keep the worker. SHIPLEAN_DB_CONNECTION is read at resolve time.
public sealed class BackupServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
        => services.AddBackups(ShipLeanBackups.Options)
            .UsePostgres(provider => provider.GetRequiredService<IConfiguration>()[DatabaseServices.ConnectionKey]
                ?? throw new InvalidOperationException($"{DatabaseServices.ConnectionKey} is not set."))
            .UseConfigReader<ShipLeanBackupConfigReader>()
            .UseInProcessRuns<ShipLeanBackupRunStore>()
            .UseFiles<ShipLeanBackupFiles>()
            .AddObserver<ShipLeanBackupObserver>();
}
