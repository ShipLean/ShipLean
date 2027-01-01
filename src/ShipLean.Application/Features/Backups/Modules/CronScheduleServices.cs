using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Cron;
using ShipLean.Contracts.Cron;
using ShipLean.Contracts;

namespace ShipLean.Application.Features.Backups.Modules;

// The cron parser and checks for Rituals. Backups use the backup package's.
public sealed class CronScheduleServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
        => services.AddSingleton<ICronSchedule, CronSchedule>();
}
