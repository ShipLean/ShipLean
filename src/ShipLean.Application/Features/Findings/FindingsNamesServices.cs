using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Findings.Names;

namespace ShipLean.Application.Features.Findings;

public sealed class FindingsNamesServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IFindingsNames, FindingsNamesReader>();
    }
}
