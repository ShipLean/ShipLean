using System.Net;
using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Backups.EndToEnd;

// Old and new versions run side by side during a deploy, so they must take the same lock. The SQL and its two numbers
// are written out here as the versions before the backup package had them.
[TestFixture]
public class BackupOldInstanceLockTests : BackupRoundTripFixture
{
    [Test]
    public async Task Lock_WhenAnOldInstanceHoldsIt_ShouldAnswerConflict()
    {
        await SaveAsync("correct horse battery staple", includeAttachments: false);
        await using var old = await OpenDatabaseAsync();
        var taken = await old.ExecuteScalarAsync<bool>("SELECT pg_try_advisory_lock(@namespace, @key)", new { @namespace = 0x42_4B_55_50, key = 1 });
        taken.ShouldBeTrue();

        using var response = await Api.PostJsonAsync("api/instance/backups/run");

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict);
        error.Code.ShouldBe(ApiErrorCodes.Conflict);
        error.Error.ShouldBe("A backup is already running.");
        // The connection goes back to the pool, so the lock is given up here and not left to it.
        await old.ExecuteAsync("SELECT pg_advisory_unlock(@namespace, @key)", new { @namespace = 0x42_4B_55_50, key = 1 });
    }
}
