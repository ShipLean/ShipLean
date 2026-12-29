using Agoda.IoC.Core;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.WebApi.Features.Mcp.Resolve;
using ShipLean.WebApi.Features.Mcp.Tools.Capture;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The workflow states: names in, StateChanges out. Every state is found by its type and exact name, never by a prefix.
[RegisterPerRequest]
public sealed class StateSettingsPlans(IProjectSettings settings, DocumentSettingsPlans documents)
{
    // A state as it will be: Name and Category after the updates, Added for one this change makes.
    private sealed record Target(Guid Id, WorkItemTypeId Type, string Name, StateCategory Category, bool Added);

    public async Task<PlannedSettings> PlanAsync(Guid projectId, StateSettingsInput input, CancellationToken cancellationToken)
    {
        var current = await settings.GetAsync(projectId, cancellationToken);
        var live = Shown(current.States).ToList();
        var changes = new SettingChanges();
        var notes = new List<string>();

        var adds = Each(input.Add, "add", (item, at) => new StateAdd(
            Guid.CreateVersion7(), CaptureSupport.ParseType(item.Type, $"{at}.type"), item.Name?.Trim() ?? string.Empty, SettingsWire.Parse<StateCategory>(item.Category, $"{at}.category")));
        var updates = Each(input.Update, "update", (item, at) => Update(live, item, at));
        var targets = live
            .Select(s => updates.FirstOrDefault(u => u.StateId == s.Id) is { } u ? new Target(s.Id, s.Type, u.Name, u.Category, false) : new Target(s.Id, s.Type, s.Name, s.Category, false))
            .Concat(adds.Select(a => new Target(a.Id, a.Type, a.Name, a.Category, true)))
            .ToList();
        var removes = Each(input.Remove, "remove", (item, at) => Remove(live, targets, item, at));
        var orders = Each(input.Order, "order", (item, at) => Order(targets, removes, item, at));

        foreach (var add in adds)
        {
            changes.Add(Field(add.Type, add.Name), null, $"{add.Name} ({SettingsWire.Of(add.Category)})");
        }

        foreach (var update in updates)
        {
            var state = live.Single(s => s.Id == update.StateId);
            changes.Add(Field(state.Type, state.Name), $"{state.Name} ({SettingsWire.Of(state.Category)})", $"{update.Name} ({SettingsWire.Of(update.Category)})");
        }

        foreach (var order in orders)
        {
            var remaining = Remaining(targets, removes, order.Type).ToList();
            var after = order.StateIds.Select(id => remaining.Single(t => t.Id == id)).Select(t => t.Name);
            changes.Add($"{CaptureSupport.TypeName(order.Type)}.order", Names(remaining.Select(t => t.Name)), Names(after));
        }

        foreach (var remove in removes)
        {
            var state = live.Single(s => s.Id == remove.StateId);
            var to = targets.Single(t => t.Id == remove.TargetStateId);
            changes.Add(Field(state.Type, state.Name), $"{state.Name} ({SettingsWire.Of(state.Category)})", "removed");
            notes.Add($"Removing {CaptureSupport.TypeName(state.Type)} state {state.Name} moves its {state.ItemCount} item{(state.ItemCount == 1 ? "" : "s")} to {to.Name}.");
        }

        return documents.Planned(
            projectId, "states", "states", changes, notes,
            new ProjectSettingsChange(DocumentSettingsPlans.Kept(current.General), DocumentSettingsPlans.KeptUnit(current.Sprints), new StateChanges(adds, updates, orders, removes)));
    }

    // The states of the types agents work with: the hidden types (background work, meetings) are for the settings page.
    public static IEnumerable<StateDto> Shown(IEnumerable<StateDto> states) => states.Where(s => !WorkItemTypeRules.IsHidden(s.Type));

    private static List<TOut> Each<TIn, TOut>(IReadOnlyList<TIn>? items, string name, Func<TIn, string, TOut> map)
        => [.. (items ?? []).Select((item, i) => item is null ? throw ApiException.Validation("An entry is empty.", $"states.{name}[{i}]") : map(item, $"states.{name}[{i}]"))];

    private static StateUpdate Update(List<StateDto> live, StateUpdateInput item, string at)
    {
        var state = Live(live, item.Type, item.Name, at);
        return new StateUpdate(
            state.Id,
            string.IsNullOrWhiteSpace(item.NewName) ? state.Name : item.NewName.Trim(),
            item.Category is { } category ? SettingsWire.Parse<StateCategory>(category, $"{at}.category") : state.Category);
    }

    private static StateRemove Remove(List<StateDto> live, List<Target> targets, StateRemoveInput item, string at)
    {
        var state = Live(live, item.Type, item.Name, at);
        return new StateRemove(state.Id, Find([.. targets.Where(t => t.Type == state.Type && t.Id != state.Id)], t => t.Name, item.MoveItemsTo, state.Type, $"{at}.move_items_to").Id);
    }

    private static StateReorder Order(List<Target> targets, List<StateRemove> removes, StateOrderInput item, string at)
    {
        var type = CaptureSupport.ParseType(item.Type, $"{at}.type");
        var remaining = Remaining(targets, removes, type).ToList();
        var ids = (item.Names ?? []).Select((name, i) => Find(remaining, t => t.Name, name, type, $"{at}.names[{i}]").Id).ToList();
        return ids.Distinct().Count() == remaining.Count && ids.Count == remaining.Count
            ? new StateReorder(type, ids)
            : throw ApiException.Validation($"List every {CaptureSupport.TypeName(type)} state once: {Names(remaining.Select(t => t.Name))}.", $"{at}.names");
    }

    private static IEnumerable<Target> Remaining(List<Target> targets, List<StateRemove> removes, WorkItemTypeId type)
        => targets.Where(t => t.Type == type && removes.All(r => r.StateId != t.Id));

    private static StateDto Live(List<StateDto> live, string? typeName, string? name, string at)
    {
        var type = CaptureSupport.ParseType(typeName, $"{at}.type");
        return Find([.. live.Where(s => s.Type == type)], s => s.Name, name, type, $"{at}.name");
    }

    private static T Find<T>(IReadOnlyList<T> states, Func<T, string> nameOf, string? wanted, WorkItemTypeId type, string field)
        where T : class
        => states.FirstOrDefault(s => NameMatcher.Same(nameOf(s), wanted ?? string.Empty))
            ?? throw ApiException.NotFound($"There is no {CaptureSupport.TypeName(type)} state \"{wanted}\". The states are: {Names(states.Select(nameOf))}.", field);

    private static string Field(WorkItemTypeId type, string name) => $"{CaptureSupport.TypeName(type)}.{name}";

    private static string Names(IEnumerable<string> names) => string.Join(", ", names);
}
