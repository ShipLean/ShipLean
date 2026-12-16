using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.IssueIntake;

namespace ShipLean.Application.Features.IssueIntake.Settings;

public sealed class SettingsServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IIssueIntakeSettings, DbIssueIntakeSettings>();
        services.AddScoped<IssueIntakeSettingsService>();
        services.AddScoped<IProjectIssueIntake>(provider => provider.GetRequiredService<IssueIntakeSettingsService>());
    }
}
