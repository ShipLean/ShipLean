namespace ShipLean.WebApi.Features.Mcp.Tools.Rituals;

// What create_ritual's preview seals: a digest of the arguments, the UTC cron the schedule meant, and how many rituals had the name already. An apply
// sent twice finds one more ritual with the name, so it is refused in place of saving a second one.
internal sealed record CreateRitualPlan(string Arguments, string Cron, int SameName);
