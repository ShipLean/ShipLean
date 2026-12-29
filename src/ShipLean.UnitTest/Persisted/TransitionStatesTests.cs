using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;

namespace ShipLean.UnitTest.Persisted;

[TestFixture]
public class TransitionStatesTests
{
    private static readonly TransitionState New = new(Guid.NewGuid(), WorkItemTypeId.Story, "New", false, StateCategory.InProgress);
    private static readonly TransitionState Active = new(Guid.NewGuid(), WorkItemTypeId.Story, "Active", false, StateCategory.InProgress);

    private static TransitionJson Transition(TransitionState? from, TransitionState to, string? toName = null, WorkItemTypeId type = WorkItemTypeId.Story)
        => new("t1", type, from is null ? null : new StateRefJson(from.Id, from.Name), new StateRefJson(to.Id, toName ?? to.Name), [new ActionJson("a1", "agent", "Go.", null)]);

    private static readonly TransitionState Waiting = new(Guid.NewGuid(), WorkItemTypeId.Story, "Waiting", false, StateCategory.InProgress);
    private static readonly TransitionState Done = new(Guid.NewGuid(), WorkItemTypeId.Story, "Done", false, StateCategory.InProgress);

    private static StateRefJson Ref(TransitionState state) => new(state.Id, state.Name);

    private static TransitionJson Several(string id, TransitionState to, params TransitionState[] froms)
        => new(id, WorkItemTypeId.Story, Ref(froms[0]), Ref(to), [new ActionJson("a1", "agent", "Go.", null)], [.. froms.Select(Ref)]);

    [Test]
    public void FromsOf_WhenTheDocumentIsOld_ShouldReadFromAsAListOfOne()
    {
        TransitionStates.FromsOf(Transition(New, Active)).ShouldBe([Ref(New)]);
        TransitionStates.FromsOf(Transition(null, Active)).ShouldBeEmpty();
    }

    [Test]
    public void Match_WhenOneOfSeveralFromsMatches_ShouldFire()
    {
        var result = TransitionStates.Match([Several("t1", Done, New, Waiting)], [New, Waiting, Done], WorkItemTypeId.Story, Waiting.Id, Done.Id);

        result.ShouldNotBeNull().Id.ShouldBe("t1");
    }

    [Test]
    public void Match_WhenANamedFromAndAnyBothMatch_ShouldPreferTheNamed()
    {
        var any = Transition(null, Done) with { Id = "any" };

        var result = TransitionStates.Match([any, Several("named", Done, New, Waiting)], [New, Waiting, Done], WorkItemTypeId.Story, Waiting.Id, Done.Id);

        result.ShouldNotBeNull().Id.ShouldBe("named");
    }

    [Test]
    public void Match_WhenTheNamedFromHasNoAgentAction_ShouldUseAny()
    {
        var any = Transition(null, Done) with { Id = "any" };
        var silent = Several("named", Done, New) with { Actions = [] };

        var result = TransitionStates.Match([silent, any], [New, Done], WorkItemTypeId.Story, New.Id, Done.Id);

        result.ShouldNotBeNull().Id.ShouldBe("any");
    }

    [Test]
    public void Match_WhenTheMatchingFromWasRemoved_ShouldNotFire()
    {
        var removed = Waiting with { Archived = true };

        var result = TransitionStates.Match([Several("t1", Done, New, Waiting)], [New, removed, Done], WorkItemTypeId.Story, Waiting.Id, Done.Id);

        result.ShouldBeNull();
    }

    [Test]
    public void Match_WhenTheTypeOrToDiffers_ShouldNotFire()
    {
        TransitionStates.Match([Several("t1", Done, New)], [New, Active, Done], WorkItemTypeId.Bug, New.Id, Done.Id).ShouldBeNull();
        TransitionStates.Match([Several("t1", Done, New)], [New, Active, Done], WorkItemTypeId.Story, New.Id, Active.Id).ShouldBeNull();
    }

    [Test]
    public void Normalize_WhenOneFromIsArchived_ShouldKeepTheTransitionValid()
    {
        var removed = Waiting with { Archived = true };

        var result = TransitionStates.Normalize([Several("t1", Done, Waiting, New)], [New, removed, Done]);

        result.Single().Froms.ShouldBe([Ref(Waiting), Ref(New)]);
        TransitionStates.IsValid(result.Single(), [New, Done]).ShouldBeTrue();
    }

    [Test]
    public void Normalize_WhenAFromIsAddedBackByName_ShouldBindIt()
    {
        var removed = Waiting with { Archived = true };
        var readded = new TransitionState(Guid.NewGuid(), WorkItemTypeId.Story, "waiting", false, StateCategory.InProgress);

        var result = TransitionStates.Normalize([Several("t1", Done, Waiting, New)], [New, removed, readded, Done]).Single();

        result.Froms.ShouldBe([Ref(readded), Ref(New)]);
        result.From.ShouldBe(Ref(readded));
    }

    [Test]
    public void Normalize_WhenAFromIsRenamed_ShouldRefreshItInFromsAndFrom()
    {
        var renamed = New with { Name = "Fresh" };

        var result = TransitionStates.Normalize([Several("t1", Done, New, Waiting)], [renamed, Waiting, Done]).Single();

        result.Froms.ShouldBe([Ref(renamed), Ref(Waiting)]);
        result.From.ShouldBe(Ref(renamed));
    }

    [Test]
    public void Normalize_WhenFromsIsNullAndNothingChanged_ShouldReturnAnEqualDocument()
    {
        TransitionJson[] document = [Transition(New, Active), Transition(null, Done) with { Id = "t2" }];

        TransitionStates.Normalize(document, [New, Active, Done]).ShouldBe(document);
    }

    [Test]
    public void Normalize_WhenFromsIsSetAndNothingChanged_ShouldReturnAnEqualDocument()
    {
        TransitionJson[] document = [Several("t1", Done, New, Waiting)];

        TransitionStates.Normalize(document, [New, Waiting, Done]).ShouldBe(document);
    }

    [Test]
    public void Normalize_WhenARebindWouldShareAFromWithAnotherTransition_ShouldLeaveThatFromAlone()
    {
        var removed = Waiting with { Archived = true };
        var readded = new TransitionState(Guid.NewGuid(), WorkItemTypeId.Story, "Waiting", false, StateCategory.InProgress);

        var result = TransitionStates.Normalize([Several("valid", Done, readded), Several("stale", Done, New, Waiting)], [New, removed, readded, Done]);

        result[1].Froms.ShouldBe([Ref(New), Ref(Waiting)]);
    }

    [Test]
    public void Normalize_WhenTwoRemovedFromsBindToOneState_ShouldBindOnlyTheFirst()
    {
        var first = Waiting with { Archived = true };
        var second = new TransitionState(Guid.NewGuid(), WorkItemTypeId.Story, "Waiting", true, StateCategory.InProgress);
        var readded = new TransitionState(Guid.NewGuid(), WorkItemTypeId.Story, "Waiting", false, StateCategory.InProgress);

        var result = TransitionStates.Normalize([Several("t1", Done, first, second)], [first, second, readded, Done]).Single();

        result.Froms.ShouldBe([Ref(readded), Ref(second)]);
    }

    [Test]
    public void Normalize_WhenToRebindsOntoALiveFrom_ShouldLeaveTheTransitionAlone()
    {
        var removed = Done with { Archived = true, Name = "New" };
        var transition = Several("t1", removed, New, Waiting);

        var result = TransitionStates.Normalize([transition], [New, Waiting, removed]);

        result.Single().To.ShouldBe(Ref(removed));
    }

    [Test]
    public void Normalize_WhenARemovedFromHasTheNameOfALaterLiveFrom_ShouldNotListItTwice()
    {
        var removed = Waiting with { Id = Guid.NewGuid(), Archived = true };
        var removedDone = Done with { Id = Guid.NewGuid(), Archived = true };

        var result = TransitionStates.Normalize([Several("t1", removedDone, removed, Waiting)], [removed, Waiting, removedDone, Done]).Single();

        result.To.ShouldBe(Ref(Done));
        result.Froms.ShouldBe([Ref(removed), Ref(Waiting)]);
    }

    [Test]
    public void Normalize_WhenRunTwiceAfterAFromAndAToWereAddedBack_ShouldChangeNothingMore()
    {
        var removed = Waiting with { Id = Guid.NewGuid(), Archived = true };
        var removedDone = Done with { Id = Guid.NewGuid(), Archived = true };
        TransitionState[] states = [New, Active, removed, Waiting, removedDone, Done];

        var once = TransitionStates.Normalize([Several("t1", Done, New, removed), Several("t2", removedDone, Active, removed)], states);
        var twice = TransitionStates.Normalize(once, states);

        twice.ShouldBe(once);
        once[1].To.ShouldBe(Ref(Done));
    }

    [Test]
    public void Match_WhenFromsIsEmpty_ShouldMatchAnyState()
    {
        var any = Transition(null, Done) with { Froms = [] };

        var result = TransitionStates.Match([any], [New, Done], WorkItemTypeId.Story, New.Id, Done.Id);

        result.ShouldNotBeNull().Id.ShouldBe("t1");
    }

    [Test]
    public void IsValid_WhenEveryFromIsGone_ShouldBeFalse()
    {
        TransitionStates.IsValid(Several("t1", Done, New, Waiting), [Done]).ShouldBeFalse();
    }

    [Test]
    public void Normalize_WhenIdIsLive_ShouldRefreshTheName()
    {
        var result = TransitionStates.Normalize([Transition(New, Active, toName: "Old name")], [New, Active]);

        result.Single().To.Name.ShouldBe("Active");
        TransitionStates.IsValid(result.Single(), [New, Active]).ShouldBeTrue();
    }

    [Test]
    public void Normalize_WhenIdIsArchivedAndNothingMatches_ShouldLeaveItInvalid()
    {
        var archived = Active with { Archived = true };
        var transition = Transition(New, Active);

        var result = TransitionStates.Normalize([transition], [New, archived]);

        result.Single().ShouldBe(transition);
        TransitionStates.IsValid(result.Single(), [New]).ShouldBeFalse();
    }

    [Test]
    public void Normalize_WhenIdIsArchivedAndALiveStateHasTheName_ShouldRebindWithTheNewId()
    {
        var archived = Active with { Archived = true };
        var readded = new TransitionState(Guid.NewGuid(), WorkItemTypeId.Story, "Active", false, StateCategory.InProgress);

        var result = TransitionStates.Normalize([Transition(New, Active)], [New, archived, readded]);

        result.Single().To.ShouldBe(new StateRefJson(readded.Id, "Active"));
        result.Single().Id.ShouldBe("t1");
        TransitionStates.IsValid(result.Single(), [New, readded]).ShouldBeTrue();
    }

    [Test]
    public void Normalize_WhenAnotherTypeHasTheSameName_ShouldLeaveItInvalid()
    {
        var archived = Active with { Archived = true };
        var bugActive = new TransitionState(Guid.NewGuid(), WorkItemTypeId.Bug, "Active", false, StateCategory.InProgress);

        var result = TransitionStates.Normalize([Transition(New, Active)], [New, archived, bugActive]);

        result.Single().To.StateId.ShouldBe(Active.Id);
    }

    [Test]
    public void Normalize_WhenTheNameIsCasedDifferently_ShouldRebindAndTakeTheLiveName()
    {
        var archived = Active with { Archived = true };
        var readded = new TransitionState(Guid.NewGuid(), WorkItemTypeId.Story, "ACTIVE", false, StateCategory.InProgress);

        var result = TransitionStates.Normalize([Transition(New, Active)], [New, archived, readded]);

        result.Single().To.ShouldBe(new StateRefJson(readded.Id, "ACTIVE"));
    }

    [Test]
    public void Normalize_WhenFromIsArchivedAndReadded_ShouldRebindFromAndKeepAnyStateAsNull()
    {
        var archivedNew = New with { Archived = true };
        var readded = new TransitionState(Guid.NewGuid(), WorkItemTypeId.Story, "new", false, StateCategory.InProgress);

        var result = TransitionStates.Normalize([Transition(New, Active), Transition(null, Active) with { Id = "t2" }], [archivedNew, readded, Active]);

        result[0].From.ShouldBe(new StateRefJson(readded.Id, "new"));
        result[1].From.ShouldBeNull();
    }

    [Test]
    public void Normalize_WhenRebindingWouldDuplicateAValidTransition_ShouldLeaveItInvalid()
    {
        var archived = Active with { Archived = true };
        var readded = new TransitionState(Guid.NewGuid(), WorkItemTypeId.Story, "Active", false, StateCategory.InProgress);
        var valid = Transition(New, readded) with { Id = "valid" };
        var stale = Transition(New, Active) with { Id = "stale" };

        var result = TransitionStates.Normalize([valid, stale], [New, archived, readded]);

        result.Single(t => t.Id == "stale").To.StateId.ShouldBe(Active.Id);
    }

    [Test]
    public void Normalize_WhenRebindingWouldGoFromAStateToItself_ShouldLeaveItInvalid()
    {
        var archived = Active with { Archived = true };
        var archivedOld = New with { Archived = true, Name = "Active" };
        var readded = new TransitionState(Guid.NewGuid(), WorkItemTypeId.Story, "Active", false, StateCategory.InProgress);

        var result = TransitionStates.Normalize([Transition(archivedOld, archived)], [archivedOld, archived, readded]);

        result.Single().To.StateId.ShouldBe(Active.Id);
    }

    [Test]
    public void Normalize_WhenRunTwice_ShouldChangeNothingMore()
    {
        var archived = Active with { Archived = true };
        var readded = new TransitionState(Guid.NewGuid(), WorkItemTypeId.Story, "active", false, StateCategory.InProgress);
        var once = TransitionStates.Normalize([Transition(New, Active, toName: "x")], [New, archived, readded]);

        TransitionStates.Normalize(once, [New, archived, readded]).ShouldBe(once);
    }

    [Test]
    public void IsValid_WhenTheStateIsOfAnotherType_ShouldBeFalse()
    {
        var bugNew = New with { Type = WorkItemTypeId.Bug };

        TransitionStates.IsValid(Transition(null, New), [bugNew]).ShouldBeFalse();
    }
}
