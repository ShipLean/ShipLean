using ShipLean.Contracts.Criteria;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;

namespace ShipLean.WebApi.Tests.WorkItems.Reads.Tree;

// What the tree reads tell the criteria evaluator about the project when they filter.
[TestFixture]
public class WorkTreeFilterSettingTests : WorkTreeReadsTestBase
{
    [TestCase(false)]
    [TestCase(true)]
    public async Task Filter_WhenRead_ShouldPassTheProjectsSprintsSetting(bool sprintsEnabled)
    {
        var project = await ArrangeProjectAsync();
        await SetSprintsEnabledAsync(project, sprintsEnabled);
        var feature = await AddAsync(project, "feature");
        var recording = new RecordingEvaluator(Evaluator);
        var reads = ReadsWith(recording);
        var filter = Where(FieldIds.Title, CriteriaOp.Equal, "x");

        await reads.StackAsync(project.ProjectId, Contracts.WorkItems.Reads.Tree.StackLevel.Requirement, filter, includeCompleted: false);
        await reads.RollupsAsync(project.ProjectId, [feature], filter);

        recording.SprintsOn.ShouldBe([sprintsEnabled, sprintsEnabled]);
    }

    private sealed class RecordingEvaluator(ICriteriaEvaluator inner) : ICriteriaEvaluator
    {
        private readonly List<bool> _told = [];

        public IReadOnlyList<bool> SprintsOn => _told;

        public IReadOnlyList<CriteriaValidationError> Validate(CriteriaJson criteria) => inner.Validate(criteria);

        public bool Matches(CriteriaJson criteria, IFieldValues item, bool sprintsOn = true) => inner.Matches(criteria, item, sprintsOn);

        public CriteriaSql ToSql(CriteriaJson criteria, string alias, bool sprintsOn = true)
        {
            _told.Add(sprintsOn);
            return inner.ToSql(criteria, alias, sprintsOn);
        }
    }
}
