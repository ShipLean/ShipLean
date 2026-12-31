using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.Demos.Assets;
using ShipLean.Application.Features.Demos.Brand;
using ShipLean.Application.Features.Demos.Data;
using ShipLean.Application.Features.Demos.Feature;
using ShipLean.Application.Features.Demos.Feature.Reads;
using ShipLean.Application.Features.Demos.Feature.Runs;
using ShipLean.Application.Features.Demos.Feature.YouTube;
using ShipLean.Application.Features.Demos.Prompt;
using ShipLean.Application.Features.Demos.Reads;
using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Application.Features.Demos.Settings;
using ShipLean.Application.Features.Demos.Upload;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Demos.Assets;

namespace ShipLean.Application.Features.Demos;

// Scoped throughout (except the stateless ISprintDemoStates): the real implementations use the scoped stores and the current user. The YouTube interfaces are registered by the YouTube module.
public sealed class DemosServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ISprintDemos, SprintDemos>();
        services.AddScoped<ISprintDemoReader, SprintDemoReader>();
        // Singleton: stateless over singletons, and the singleton MCP SprintResolver takes it.
        services.AddSingleton<ISprintDemoStates, SprintDemoStates>();
        services.AddScoped<ISprintDemoRuns, SprintDemoRuns>();
        services.AddScoped<ISprintDemoGate, SprintDemoGate>();
        services.AddScoped<ISprintDemoAutomaticRun, SprintDemoAutomaticRun>();
        services.AddScoped<ISprintDemoData, SprintDemoDataReader>();
        services.AddScoped<ISprintDemoPrompt, SprintDemoPrompt>();
        services.AddScoped<IDemoUploads, DemoUploads>();
        services.AddScoped<IDemoDelivery, DemoDelivery>();
        services.AddScoped<IDemoSettings, DemoSettings>();
        services.AddScoped<IDemoBrand, ProjectDemoBrand>();
        services.AddScoped<IDemoLogoStore, DemoLogoStore>();
        services.AddScoped<IDemoTokensStore, DemoTokensStore>();
        services.AddScoped<IDemoBrandSource, DemoBrandSource>();
        services.AddScoped<IDemoLogoUpload, DemoLogoUpload>();
        services.AddScoped<IDemoLogoDownload, DemoLogoDownload>();
        services.AddScoped<IDemoAssets, DemoAssets>();
        services.AddScoped<IDemoAssetWrites, DemoAssetWrites>();
        services.AddScoped<IDemoAssetForms, DemoAssetForms>();
        services.AddScoped<IDemoAssetFiles, DemoAssetFiles>();
        services.AddScoped<IDemoAssetTransfers, DemoAssetTransfers>();
        services.AddScoped<IFeatureDemoKeys, FeatureDemoKeys>();
        services.AddScoped<IFeatureDemoReader, FeatureDemoReader>();
        // Singleton: stateless over singletons, as ISprintDemoStates is, so singleton MCP tools can take it.
        services.AddSingleton<IFeatureDemoStates, FeatureDemoStates>();
        services.AddScoped<IFeatureDemoRuns, FeatureDemoRuns>();
        services.AddScoped<IFeatureDemoGate, FeatureDemoGate>();
        services.AddScoped<IFeatureDemoYouTubeRetry, FeatureDemoYouTubeRetry>();
        services.AddHostedService<SprintDemoAutomaticSubscriber>();
    }
}
