using System.Data.Common;
using ShipLean.Application.Fakes.Projects;
using ShipLean.Application.Features.Sprints.Metrics;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Application.Sprints;
using ShipLean.Application.Fakes.Holidays;
using ShipLean.Contracts.Holidays;
using ShipLean.Core;
using ShipLean.Core.Sprints;

namespace ShipLean.Application.Fakes.Sprints;

public sealed class InMemorySprintStore(InMemoryPlanning world, IPublicHolidays? holidays = null, IProjectEvents? events = null, ICurrentUser? currentUser = null, ITokenEstimates? estimates = null) : ISprintStore
{
    private readonly IPublicHolidays holidays = holidays ?? new InMemoryPublicHolidays();

    public Task<SprintDto> CreateAsync(Guid projectId, SprintCreate create, DbTransaction? transaction, CancellationToken cancellationToken = default)
        => Task.FromResult(Open(world, projectId, create));

    // The create rule, callable inside another fake's critical section (the project factory's Sprint 1).
    public static SprintDto Open(InMemoryPlanning world, Guid projectId, SprintCreate create)
    {
        lock (world.Gate)
        {
            world.Project(projectId);
            Check(world, projectId, null, create.Name, create.StartDate, create.EndDate);
            var sprint = new InMemoryPlanning.SprintRow { Id = Guid.NewGuid(), ProjectId = projectId, Name = create.Name.Trim(), Start = create.StartDate, End = create.EndDate, Goal = create.Goal ?? string.Empty };
            world.Sprints.Add(sprint);
            return world.ToDto(sprint);
        }
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        lock (world.Gate)
        {
            var sprint = world.Sprint(id);
            if (world.Items.Any(i => i.SprintId == id))
            {
                throw ApiException.Conflict($"{sprint.Name} has work items, so it can't be deleted. Move them to another sprint or the backlog first.");
            }

            world.Sprints.Remove(sprint);
            return Task.CompletedTask;
        }
    }

    public Task<SprintDto> UpdateAsync(Guid id, SprintUpdate update, CancellationToken cancellationToken = default)
    {
        lock (world.Gate)
        {
            var sprint = world.Sprint(id);
            var name = update.Name ?? sprint.Name;
            var start = update.StartDate ?? sprint.Start;
            var end = update.EndDate ?? sprint.End;
            if ((start != sprint.Start || end != sprint.End) && sprint.Rollover == RolloverStatus.Decided && sprint.End < world.Today)
            {
                throw ApiException.Validation("A closed sprint's dates can't change.");
            }

            Check(world, sprint.ProjectId, id, name, start, end);
            sprint.Name = name.Trim();
            sprint.Start = start;
            sprint.End = end;
            sprint.Goal = update.Goal ?? sprint.Goal;
            return Task.FromResult(world.ToDto(sprint));
        }
    }

    public async Task<SprintCapacityDto> GetCapacityAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        var calendar = await CalendarAsync(world, holidays, sprintId, cancellationToken);
        var inTokens = await InTokensAsync(sprintId, cancellationToken);
        lock (world.Gate)
        {
            var sprint = world.Sprint(sprintId);
            return inTokens
                ? new SprintCapacityDto(
                    sprint.Id, [], 0, null, 0, calendar.WorkingDays, calendar.DefaultDays, calendar.HolidayDtos(),
                    world.Project(sprint.ProjectId).HolidayCountry, sprint.End < world.Today)
                : Capacity(sprint, calendar);
        }
    }

    public async Task<SprintCapacityDto> PutCapacityAsync(Guid sprintId, SprintCapacityPut capacities, CancellationToken cancellationToken = default)
    {
        if (capacities?.Members is null || capacities.Members.Any(m => m is null))
        {
            throw ApiException.Validation("Capacity needs its list of members.");
        }

        var calendar = await CalendarAsync(world, holidays, sprintId, cancellationToken);
        if (await InTokensAsync(sprintId, cancellationToken))
        {
            throw ApiException.Validation("This project estimates in tokens, so sprints have no capacity.");
        }

        lock (world.Gate)
        {
            var sprint = world.Sprint(sprintId);
            var project = world.Project(sprint.ProjectId);
            if (sprint.End < world.Today)
            {
                throw ApiException.Validation("An ended sprint's capacity can't change.");
            }
            if (capacities.Members.Count > 0 && capacities.Velocity is null)
            {
                throw ApiException.Validation("Capacity needs a velocity.");
            }
            if (capacities.Velocity is < 0 or > CapacityPoints.Largest)
            {
                throw ApiException.Validation("Velocity is zero or more points, up to 9999.99.");
            }
            if (capacities.Velocity is { } velocity && decimal.Round(velocity, 2) != velocity)
            {
                throw ApiException.Validation("Velocity has at most two decimal places.");
            }
            if (capacities.Members.Any(m => m.Days is { } days && (days < 0 || days > calendar.WorkingDays || days * 2 != decimal.Truncate(days * 2))))
            {
                throw ApiException.Validation($"Days are between 0 and {calendar.WorkingDays}, in steps of half a day.");
            }
            if (capacities.Members.Select(m => m.UserId).Distinct().Count() != capacities.Members.Count)
            {
                throw ApiException.Validation("A member can only be listed once.");
            }
            if (capacities.Members.Any(m => !project.Members.ContainsKey(m.UserId)))
            {
                throw ApiException.Validation("Capacity can only be entered for members of the project.");
            }
            sprint.Velocity = capacities.Velocity ?? sprint.Velocity;
            foreach (var left in sprint.Capacity.Keys.Except(capacities.Members.Select(m => m.UserId)).ToList())
            {
                sprint.Capacity[left] = (sprint.Capacity[left].Points, sprint.Capacity[left].Note, true, sprint.Capacity[left].Days);
            }
            foreach (var row in capacities.Members)
            {
                var points = CapacityPoints.For(capacities.Velocity ?? 0m, capacities.Members.Count, calendar.Effective(row.Days), calendar.WorkingDays);
                sprint.Capacity[row.UserId] = (points, row.Note, false, row.Days);
            }
            return Capacity(sprint, calendar);
        }
    }

    // The sprint's calendar: its working days and the holidays of the project's country on them.
    public static async Task<CapacityCalendar> CalendarAsync(InMemoryPlanning world, IPublicHolidays holidays, Guid sprintId, CancellationToken cancellationToken)
    {
        DateOnly start;
        DateOnly end;
        string? country;
        IReadOnlyList<int> workingDays;
        lock (world.Gate)
        {
            var sprint = world.Sprint(sprintId);
            var project = world.Project(sprint.ProjectId);
            (start, end, country, workingDays) = (sprint.Start, sprint.End, project.HolidayCountry, [.. project.WorkingDays]);
        }
        return await CapacityCalendar.LoadAsync(holidays, country, workingDays, start, end, cancellationToken);
    }

    public async Task<RolloverDto> GetRolloverAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        Guid projectId;
        List<Guid> ids;
        List<Guid> nextIds;
        lock (world.Gate)
        {
            projectId = world.Sprint(sprintId).ProjectId;
            var next = NextOf(world.Sprint(sprintId));
            ids = [.. world.CountedItems(sprintId).Select(i => i.Id)];
            nextIds = next is null ? [] : [.. world.CountedItems(next.Id).Where(i => !IsRemoved(i)).Select(i => i.Id)];
        }

        var tokens = estimates is null ? null : await estimates.ForAsync(projectId, [.. ids, .. nextIds], cancellationToken);
        lock (world.Gate)
        {
            var sprint = world.Sprint(sprintId);
            var next = NextOf(sprint);
            var items = world.CountedItems(sprintId).Where(i => i.CompletedOn is null && !IsRemoved(i))
                .Select(i => ToRolloverItem(i, next?.Id))
                .Select(i => tokens is null ? i : i with { Points = null, Tokens = tokens[i.WorkItemId] }).ToList();
            var status = sprint.Rollover ?? Contracts.Sprints.RolloverStatus.Pending;
            var nextCapacity = tokens is null ? world.TeamCapacity(next) : null;
            var nextPoints = tokens is null && next is not null ? world.CountedItems(next.Id).Sum(i => i.Points ?? 0) : 0;
            return new RolloverDto(
                Ref(sprint), status, items, next is null ? null : Ref(next), nextCapacity, nextPoints, sprint.End > world.Today,
                tokens is null ? null : SprintMetrics.Total(nextIds.Select(id => tokens[id])));
        }
    }

    public async Task<SprintDto> RolloverAsync(Guid sprintId, RolloverRequest request, CancellationToken cancellationToken = default)
    {
        SprintDto dto;
        Guid projectId;
        lock (world.Gate)
        {
            var sprint = world.Sprint(sprintId);
            if (sprint.End > world.Today && !request.EndToday)
            {
                throw ApiException.Validation("The sprint has not ended.");
            }
            if (sprint.End > world.Today && sprint.Start > world.Today)
            {
                throw ApiException.Validation("The sprint has not started, so there is nothing to close.");
            }
            foreach (var move in request.Moves)
            {
                var item = world.Items.FirstOrDefault(i => i.Id == move.WorkItemId) ?? throw ApiException.NotFound("There is no such work item.");
                if (item.SprintId != sprintId)
                {
                    throw ApiException.Validation("That item is not in the sprint.");
                }
                if (move.TargetSprintId is { } target && world.Sprint(target).ProjectId != sprint.ProjectId)
                {
                    throw ApiException.Validation("The target sprint belongs to another project.");
                }
            }
            foreach (var move in request.Moves)
            {
                world.MoveItem(move.WorkItemId, move.TargetSprintId, world.Today);
            }
            if (sprint.End > world.Today)
            {
                sprint.End = world.Today;
            }
            sprint.Rollover = Contracts.Sprints.RolloverStatus.Decided;
            dto = world.ToDto(sprint);
            projectId = sprint.ProjectId;
        }

        if (events is not null)
        {
            await events.PublishAsync(new SprintClosed(projectId, sprintId, currentUser?.Id ?? Guid.Empty));
        }

        return dto;
    }

    private InMemoryPlanning.SprintRow? NextOf(InMemoryPlanning.SprintRow sprint)
        => world.Sprints.Where(s => s.ProjectId == sprint.ProjectId && s.Start > sprint.End).OrderBy(s => s.Start).FirstOrDefault();

    private bool IsRemoved(InMemoryPlanning.ItemRow item) => world.States.Single(s => s.Id == item.StateId).Category == StateCategory.Removed;

    private async Task<bool> InTokensAsync(Guid sprintId, CancellationToken cancellationToken)
    {
        if (estimates is null)
        {
            return false;
        }

        Guid projectId;
        lock (world.Gate)
        {
            projectId = world.Sprint(sprintId).ProjectId;
        }

        return await estimates.UnitAsync(projectId, cancellationToken) == EstimateUnit.Tokens;
    }

    private static void Check(InMemoryPlanning world, Guid projectId, Guid? self, string name, DateOnly start, DateOnly end)
    {
        if (string.IsNullOrWhiteSpace(name) || end < start)
        {
            throw ApiException.Validation("A sprint needs a name and an end on or after its start.");
        }
        var others = world.Sprints.Where(s => s.ProjectId == projectId && s.Id != self).ToList();
        if (others.Any(s => s.Start <= end && start <= s.End))
        {
            throw ApiException.Validation("Sprints cannot overlap.");
        }
        if (others.Any(s => string.Equals(s.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            throw ApiException.Conflict("A sprint with that name exists.");
        }
    }

    private RolloverItemDto ToRolloverItem(InMemoryPlanning.ItemRow item, Guid? targetSprintId)
    {
        var state = world.States.Single(s => s.Id == item.StateId);
        var tasks = world.Items.Where(t => t.ParentId == item.Id && t.Type == WorkItemTypeId.Task).ToList();
        return new RolloverItemDto(
            item.Id, item.Key, item.Title, item.Type, new StateRef(state.Id, state.Name, state.Category),
            item.AssigneeId is { } assignee ? world.Users[assignee].User : null, item.Points,
            tasks.Count(t => world.States.Single(s => s.Id == t.StateId).Category is not (StateCategory.Completed or StateCategory.Removed)), tasks.Count, targetSprintId);
    }

    private SprintCapacityDto Capacity(InMemoryPlanning.SprintRow sprint, CapacityCalendar calendar)
    {
        var members = sprint.Capacity.Where(c => !c.Value.Archived).Select(c => new MemberCapacityDto(world.Users[c.Key].User, c.Value.Days, c.Value.Points, c.Value.Note)).ToList();
        var project = world.Project(sprint.ProjectId);
        var previous = world.Sprints.Where(s => s.ProjectId == sprint.ProjectId && s.Velocity is not null && s.Start < sprint.Start).OrderByDescending(s => s.Start).FirstOrDefault()?.Velocity;
        var fallback = previous ?? project.VelocityOverride ?? world.Velocity(sprint.ProjectId).Average;
        var velocityDefault = Math.Min(CapacityPoints.Largest, decimal.Round(fallback, 1, MidpointRounding.AwayFromZero));
        return new SprintCapacityDto(
            sprint.Id, members, members.Sum(m => m.Points), sprint.Velocity, velocityDefault, calendar.WorkingDays, calendar.DefaultDays,
            calendar.HolidayDtos(), project.HolidayCountry, sprint.End < world.Today);
    }

    private SprintRef Ref(InMemoryPlanning.SprintRow sprint) => new(sprint.Id, sprint.Name, SprintLabels.Phase(sprint.Start, sprint.End, world.Today).ToStatus());
}
