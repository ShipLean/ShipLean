using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Backups.Dtos;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Infrastructure;

namespace ShipLean.WebApi.Tests.Backups.EndToEnd;

// What a finished run tells the rest of the app, through the real app and job: its usage event and its count.
[TestFixture]
public class BackupRunReportingTests : BackupRoundTripFixture
{
    private readonly ScopedMeterFactory _meters = new();
    private readonly MeterListener _listener = new();
    private TaskCompletionSource<string?> _counted = null!;

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    protected override Action<IServiceCollection> ConfigureTestServices => services => services.AddSingleton<IMeterFactory>(_meters);

    [OneTimeSetUp]
    public void Listen()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Scope == _meters && instrument.Meter.Name == "ShipLean" && instrument.Name == "shiplean.backup.runs")
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((_, _, tags, _) => _counted.TrySetResult(tags.ToArray().Single(t => t.Key == "outcome").Value as string));
        _listener.Start();
    }

    [OneTimeTearDown]
    public void StopListening()
    {
        _listener.Dispose();
        _meters.Dispose();
    }

    [SetUp]
    public async Task ArrangeRun()
    {
        _counted = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Recorder.Clear();
        await SaveAsync("correct horse battery staple", includeAttachments: false);
    }

    [Test]
    public async Task Run_WhenFinished_ShouldTrackRunFinished()
    {
        var run = await RunNowAsync();

        run.State.ShouldBe(BackupRunState.Succeeded, run.Error);
        var finished = await Recorder.WaitForAsync(e => e.Name == UsageEventNames.BackupRunFinished, Bounded.Limit);
        finished.Outcome.ShouldBe(UsageOutcome.Ok);
    }

    [Test]
    public async Task Run_WhenFinished_ShouldCountOnTheShipLeanMeter()
    {
        var run = await RunNowAsync();

        run.State.ShouldBe(BackupRunState.Succeeded, run.Error);
        await Bounded.WithinAsync(_counted.Task, "a count on shiplean.backup.runs");
        (await _counted.Task).ShouldBe("succeeded");
    }
}
