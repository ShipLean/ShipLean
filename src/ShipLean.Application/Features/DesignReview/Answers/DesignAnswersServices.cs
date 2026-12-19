using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.DesignReview;

namespace ShipLean.Application.Features.DesignReview.Answers;

public sealed class DesignAnswersServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
        => services.AddScoped<IDesignAnswerReads, FakeDesignAnswerReads>();
}
