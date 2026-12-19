using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.DesignReview;

namespace ShipLean.Application.Features.DesignReview.Comments;

public sealed class DesignCommentsServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<DesignCommentReads>();
        services.AddScoped<IDesignCommentReads>(provider => provider.GetRequiredService<DesignCommentReads>());
    }
}
