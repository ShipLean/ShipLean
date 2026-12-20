using System.Text.Json;
using System.Text.Json.Nodes;
using ShipLean.Contracts.Rituals;
using ShipLean.TestSupport.Rituals;
using ShipLean.UnitTest.Persisted;
using Shouldly;

namespace ShipLean.UnitTest.Dtos.Rituals;

// Every ritual wire fixture survives a round trip through its DTO with the API's options: nothing lost and nothing added.
[TestFixture]
public class RitualDtoPinnedTests
{
    private static readonly JsonSerializerOptions Options = ApiJson.CreateOptions();

    private static IEnumerable<TestCaseData> Fixtures()
    {
        foreach (var (file, type) in new[]
        {
            ("ritual-list.json", typeof(RitualListDto)),
            ("ritual-mark.json", typeof(RitualMarkDto)),
            ("ritual-form.json", typeof(RitualFormDto)),
            ("ritual-put.json", typeof(RitualPutDto)),
            ("ritual-schedule-preview.json", typeof(RitualSchedulePreviewDto)),
            ("ritual.json", typeof(RitualDto)),
            ("ritual-runs.json", typeof(RitualRunsDto)),
            ("ritual-run.json", typeof(RitualRunDetailDto)),
        })
        {
            yield return new TestCaseData(file, type).SetArgDisplayNames(file);
        }
    }

    [TestCaseSource(nameof(Fixtures))]
    public void Fixture_WhenRoundTripped_ShouldMatchThePinnedFile(string file, Type type)
    {
        var document = RitualFixtures.Read(file);

        var dto = document.Deserialize(type, Options);

        dto.ShouldNotBeNull();
        var written = JsonSerializer.SerializeToNode(dto, type, Options);
        JsonNode.DeepEquals(document, written).ShouldBeTrue(written?.ToJsonString());
    }

    [Test]
    public void Files_WhenListed_ShouldEachHaveARoundTrip()
    {
        RitualFixtures.WireFiles().ShouldBe(
            ["ritual-form.json", "ritual-list.json", "ritual-mark.json", "ritual-put.json", "ritual-run.json", "ritual-runs.json", "ritual-schedule-preview.json", "ritual.json"]);
    }

    [Test]
    public void Run_WhenNeedsInputRead_ShouldCarryTypedValues()
    {
        var dto = RitualFixtures.Read("ritual-run.json").Deserialize<RitualRunDetailDto>(Options)!;

        dto.Run.State.ShouldBe(RitualRunState.NeedsInput);
        dto.Run.Trigger.ShouldBe(RitualRunTriggerDto.Schedule);
        dto.Session!.Live.ShouldBeTrue();
        dto.ClosingMessage.ShouldBeNull();
    }

    [Test]
    public void Runs_WhenSkippedAsMissedRead_ShouldCarryTheReason()
    {
        var dto = RitualFixtures.Read("ritual-runs.json").Deserialize<RitualRunsDto>(Options)!;

        dto.Runs.Select(r => r.Reason).ShouldBe([null, null, RitualRunReasonDto.Missed, null]);
        dto.Runs.Select(r => r.Unseen).ShouldBe([false, false, false, true]);
    }

    [Test]
    public void List_WhenARitualIsOffRead_ShouldHaveNoDueTimeAndNoLastRun()
    {
        var off = RitualFixtures.Read("ritual-list.json").Deserialize<RitualListDto>(Options)!.Rituals[2];

        off.Enabled.ShouldBeFalse();
        off.NextDueAt.ShouldBeNull();
        off.LastRun.ShouldBeNull();
    }
}
