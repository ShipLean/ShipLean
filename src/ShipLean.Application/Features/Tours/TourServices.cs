using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Tours;

namespace ShipLean.Application.Features.Tours;

// Register is public so a test fixture can opt back into the real state over the host default.
public sealed class TourServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration) => Register(services);

    public static void Register(IServiceCollection services) => services.AddSingleton<ITourState, TourState>();
}
