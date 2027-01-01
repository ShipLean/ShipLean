using Microsoft.AspNetCore.Connections;
using Npgsql;
using ShipLean.Contracts.Findings;

namespace ShipLean.WebApi.Tests.Findings.Collector;

// An intake that fails as a broken database would, with a message that quotes what was sent. The app name picks the failure.
internal sealed class ThrowingIntake : IFindingsIntake
{
    public const string Refused = "refused-";
    public const string Dropped = "dropped-";

    public Task<FindingsIntakeResult> StoreAsync(FindingsBatchDto batch, FindingsSender sender, CancellationToken cancellationToken)
    {
        var message = $"Could not store {batch.App}";
        if (batch.App!.StartsWith(Refused, StringComparison.Ordinal))
        {
            throw new PostgresException(message, "ERROR", "ERROR", PostgresErrorCodes.DiskFull, detail: message);
        }

        if (batch.App.StartsWith(Dropped, StringComparison.Ordinal))
        {
            throw new ConnectionResetException(message);
        }

        throw new InvalidOperationException(message);
    }
}
