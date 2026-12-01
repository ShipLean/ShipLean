using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Meetings;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Meetings.Reads;

// What the meeting page shows of a collapsed transcript: line and word counts and an opening, with the text left out.
[TestFixture]
public class MeetingTranscriptStatsTests : ApiFixture
{
    private static readonly DateTimeOffset Day = new(2026, 10, 19, 9, 10, 0, TimeSpan.Zero);

    private IMeetingStore _store = null!;
    private string _long = null!;
    private string _none = null!;

    [OneTimeSetUp]
    public async Task ArrangeAsync()
    {
        _store = Host.Services.GetRequiredService<IMeetingStore>();
        await using var connection = await OpenDatabaseAsync();
        var transcript = "\n[00:00:03] Priya Shah: Okay, we're recording. This is the design review.\n\n[00:00:09] Mei Lin:  Thanks   Priya.\n  \nTom: Fine.\n";
        _long = (await new MeetingBuilder(SeedIds.Projects.Pay).WithTitle("Long").StartedAt(Day).WithTranscript(transcript).InsertAsync(connection)).Key;
        _none = (await new MeetingBuilder(SeedIds.Projects.Pay).WithTitle("Silent").StartedAt(Day.AddDays(1)).InsertAsync(connection)).Key;
    }

    [Test]
    public async Task Get_WhenTranscriptNotAsked_ShouldCountNonBlankLinesAndWordsWithoutSendingTheText()
    {
        var meeting = await _store.GetAsync(_long, false);

        (meeting.Transcript, meeting.TranscriptLineCount, meeting.TranscriptWordCount).ShouldBe((null, 3, 18));
    }

    [Test]
    public async Task Get_WhenTranscriptIsLong_ShouldPreviewItsFirstHundredCharactersWithoutLeadingBlanks()
    {
        var meeting = await _store.GetAsync(_long, false);

        meeting.TranscriptPreview.ShouldBe("[00:00:03] Priya Shah: Okay, we're recording. This is the design review.\n\n[00:00:09] Mei Lin:  Thank");
    }

    [Test]
    public async Task Get_WhenThereIsNoTranscript_ShouldHaveNoCountsOrPreview()
    {
        var meeting = await _store.GetAsync(_none, false);

        (meeting.HasTranscript, meeting.TranscriptLineCount, meeting.TranscriptWordCount, meeting.TranscriptPreview).ShouldBe((false, null, null, null));
    }
}
