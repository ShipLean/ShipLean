using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Findings;

namespace ShipLean.Application.Features.Findings;

public sealed class FindingsViewReaderServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IFindingsView, FindingsViewReader>();
    }
}
