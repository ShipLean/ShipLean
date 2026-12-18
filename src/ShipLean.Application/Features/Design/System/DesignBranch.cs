namespace ShipLean.Application.Features.Design;

// The branch a project's design system is read from: its base branch without the spaces around it, or main when there is none.
// One rule for the reader, the page and the claim query (which does the same in SQL), so a row and a project agree.
public static class DesignBranch
{
    public const string Default = "main";

    public static string From(string? setting) => string.IsNullOrWhiteSpace(setting) ? Default : setting.Trim();
}
