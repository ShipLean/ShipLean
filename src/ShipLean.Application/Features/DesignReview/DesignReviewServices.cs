using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.DesignReview;

namespace ShipLean.Application.Features.DesignReview;

public sealed class DesignReviewServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IDesignReviewGate, DesignReviewGate>();
        services.AddSingleton<IDesignReviewEvents, DesignReviewEvents>();
    }
}
