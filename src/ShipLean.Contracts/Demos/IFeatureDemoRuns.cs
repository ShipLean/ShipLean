namespace ShipLean.Contracts.Demos;

public interface IFeatureDemoRuns
{
    // The Create demo button: sends the job to the project's agent integration, or holds it until the Feature's retro analysis is saved.
    Task<FeatureDemoDto> CreateFromButtonAsync(Guid featureId, CancellationToken cancellationToken = default);

    // Hands the filming instructions to the agent that asked, which makes the video itself.
    Task<FeatureDemoHandover> CreateForAgentAsync(Guid featureId, string baseUrl, string agentStamp, Guid? authorizationId, CancellationToken cancellationToken = default);
}
