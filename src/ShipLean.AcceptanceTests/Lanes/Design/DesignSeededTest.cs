using Microsoft.Extensions.DependencyInjection;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Contracts.Blobs;
using ShipLean.LocalEnvironment.Blobs;

namespace ShipLean.AcceptanceTests.Lanes.Design;

// A seeded acceptance test whose host keeps blobs in memory (nothing is written to a shared folder) and holds the seed's attachment bytes.
// Acceptance hosts start with an empty blob store, so every Design acceptance class that opens SHIP-104's files derives from this.
public abstract class DesignSeededTest : SeededAcceptanceTest
{
    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IBlobStore, InMemoryBlobStore>();

    [OneTimeSetUp]
    public Task PutSeedAttachmentBlobs() => SeedAttachmentBlobs.PutAllAsync(Host.Services.GetRequiredService<IBlobStore>());
}
