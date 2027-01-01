using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Findings.Report;

namespace ShipLean.Application.Features.Findings;

public sealed class FindingsReportServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IFindingsReport, FindingsReportReader>();
    }
}
