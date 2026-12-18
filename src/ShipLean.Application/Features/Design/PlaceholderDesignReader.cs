using ShipLean.Contracts.Design;

namespace ShipLean.Application.Features.Design;

// TODO: replaced by the reader that reads the project's repository through the code host and saves the row.
public sealed class PlaceholderDesignReader : IDesignReader
{
    public Task ReadAsync(Guid projectId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
